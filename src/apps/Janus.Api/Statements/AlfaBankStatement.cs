using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Janus.Api.Resources;
using Janus.Budget.Contracts;

namespace Janus.Api.Statements;

/*
 * Разбирает выписку по счёту, которую Альфа-Банк отдаёт в формате XLSX: одна строка — одна операция.
 * Столбцы находятся по названиям. Строка с ошибкой отклоняет весь файл: пропущенная молча исказила бы остаток.
 */
internal static partial class AlfaBankStatement
{
    private const string DATE = "Дата операции";
    private const string ACCOUNT_NAME = "Название счета";
    private const string ACCOUNT_NUMBER = "Номер счета";
    private const string CARD_NAME = "Название карты";

    // С этих цифр начинаются номера счетов, на которых брокер хранит деньги клиентов. Они заданы планом счетов Банка России.
    private const string BROKERAGE_PREFIX = "30601";
    private const string CARD_NUMBER = "Номер карты";
    private const string DESCRIPTION = "Описание операции";
    private const string AMOUNT = "Сумма";
    private const string CURRENCY = "Валюта";
    private const string STATUS = "Статус";
    private const string CATEGORY = "Категория";
    private const string MCC = "MCC код";
    private const string KIND = "Тип";

    // Без этих столбцов выписка тоже загружается.
    private const string POSTED_DATE = "Дата проводки";
    private const string COMMENT = "Комментарий";
    private const string CASHBACK = "Кэшбэк";
    private const string CASHBACK_UNIT = "Тип кэшбэка";

    private const string STATUS_PENDING = "В обработке";
    private const string KIND_EXPENSE = "Списание";
    private const string KIND_INCOME = "Пополнение";
    private const string DATE_FORMAT = "dd.MM.yyyy";
    private const string CONTRACT_DATE_FORMAT = "ddMMyy";
    private const string CONTRACT_LONG_DATE_FORMAT = "dd.MM.yyyy";
    private const decimal ROUNDING_ERROR = 0.000001m;

    private static readonly string[] _requiredColumns =
        [DATE, ACCOUNT_NAME, ACCOUNT_NUMBER, CARD_NUMBER, DESCRIPTION, AMOUNT, CURRENCY, STATUS, CATEGORY, MCC, KIND];

    private static readonly string[] _roubles = ["RUR", "RUB"];

    // Так банк отмечает операции, для которых категории нет.
    private static readonly string[] _emptyCategories = ["Прочие расходы", "Пополнения"];

    public static BankStatement Parse(byte[] file)
    {
        ArgumentNullException.ThrowIfNull(file);

        Dictionary<string, string>? columns = null;
        Dictionary<string, BankAccount> accounts = [];
        Dictionary<string, int> repeats = [];
        List<StatementOperation> operations = [];
        int foreignCount = 0;

        foreach ((int number, IReadOnlyDictionary<string, string> cells) in XlsxRows.Read(file))
        {
            if (columns is null)
            {
                columns = GetColumns(cells);
                continue;
            }

            Dictionary<string, string> row = columns
                .Where(column => cells.ContainsKey(column.Value))
                .ToDictionary(column => column.Key, column => cells[column.Value]);

            if (row.Count == 0)
            {
                continue;
            }

            if (!_roubles.Contains(GetRequired(row, CURRENCY, number)))
            {
                foreignCount++;
                continue;
            }

            StatementOperation operation = ParseOperation(row, number, repeats);
            AddAccount(accounts, operation, row);
            operations.Add(operation);
        }

        return operations.Count == 0
            ? throw new StatementFormatException(columns is null ? ApiTexts.STATEMENT_UNREADABLE : ApiTexts.STATEMENT_EMPTY)
            : new BankStatement(accounts, operations, foreignCount);
    }

    /*
     * Название операции для списка: торговая точка без города, номеров счетов и служебных полей.
     * Описание по карте выглядит как «ГОРОД\ТОЧКА», а у старых операций начинается с номера карты.
     */
    internal static string? GetTitle(string description, bool isCard)
    {
        // Кавычки банк выгружает экранированными.
        string text = WebUtility.HtmlDecode(description);

        if (CardPrefix().Match(text) is { Success: true } prefix)
        {
            string place = CardSuffix().Replace(text[prefix.Length..], string.Empty);
            text = place.Split('\\', '/')[^1].Split('>')[0];
        }
        else if (isCard && text.IndexOfAny(['\\', '/']) is >= 0 and int separator && separator < text.Length - 1)
        {
            text = text[(separator + 1)..];
        }

        text = Spaces().Replace(AccountNumbers().Replace(text, string.Empty), " ").Trim();

        if (text.Length > BudgetLimits.OPERATION_TITLE_MAX_LENGTH)
        {
            text = text[..BudgetLimits.OPERATION_TITLE_MAX_LENGTH].TrimEnd();
        }

        return text.Length == 0 ? null : text;
    }

    // Так банк называет перевод между счетами одного клиента. Номера второго счёта в этих описаниях обычно нет.
    internal static bool IsOwnTransfer(string? title)
    {
        return title is not null && OwnTransfer().IsMatch(title);
    }

    // Пополнение брокерского счёта и вывод с него банк называет, даже когда номера счёта в описании нет.
    internal static bool IsBrokerageTransfer(string? title)
    {
        return title is not null && BrokerageTransfer().IsMatch(title);
    }

    // Деньги за купленные и проданные бумаги. Какие это бумаги, банк в выписке не пишет.
    internal static bool IsTrade(string? title)
    {
        return title is not null && Trade().IsMatch(title);
    }

    // Возвращает true, если банк ещё не провёл операцию с таким статусом.
    internal static bool IsPending(string? status)
    {
        return status == STATUS_PENDING;
    }

    // Списание с кредитного счёта, которое только сообщает о погашении основного долга. Проценты и комиссии банк называет иначе.
    internal static bool IsRepaymentRecord(string? description)
    {
        return description is not null && RepaymentRecord().IsMatch(description);
    }

    // Возвращает то, что банк написал о выплате процентов, или null, если это не она. Проценты по вкладам и кредитам называются иначе.
    internal static BankInterest? FindInterest(string? description)
    {
        if (description is null || Interest().Match(description) is not { Success: true } interest)
        {
            return null;
        }

        InterestBasis? basis = interest.Groups[1].Value.ToUpperInvariant() switch
        {
            "ЕЖЕДНЕВНЫЙ" => InterestBasis.DailyBalance,
            "МИНИМАЛЬНЫЙ" => InterestBasis.MonthlyMinimum,
            _ => null,
        };
        Match month = InterestMonth().Match(description);
        Match rate = InterestRate().Match(description);

        return new BankInterest(
            basis,
            ParseOptionalDate($"01.{month.Groups[1].Value}", DATE_FORMAT),
            rate.Success ? decimal.Parse(rate.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture) : null);
    }

    // Возвращает вид счёта, если его видно по номеру, иначе null.
    internal static string? FindKind(string number)
    {
        ArgumentNullException.ThrowIfNull(number);

        return number.StartsWith(BROKERAGE_PREFIX, StringComparison.Ordinal) ? AccountKinds.BROKERAGE : null;
    }

    /*
     * Вид счёта банк отдельно не указывает. Накопительный виден по выплате процентов, остальные — по номеру и по названию счёта или карты.
     * Достаточно одной такой строки.
     */
    private static void AddAccount(Dictionary<string, BankAccount> accounts, StatementOperation operation, Dictionary<string, string> row)
    {
        string number = operation.AccountNumber;
        string name = row.GetValueOrDefault(ACCOUNT_NAME, string.Empty);
        BankInterest? interest = operation.Kind == OperationKind.Income ? FindInterest(row.GetValueOrDefault(DESCRIPTION)) : null;
        string? kind = FindKind(number, name, row.GetValueOrDefault(CARD_NAME, string.Empty)) ?? (interest is null ? null : AccountKinds.SAVINGS);
        SaveSavingsAccountRequest? settings = kind == AccountKinds.SAVINGS && interest?.Basis is { } basis
            ? new SaveSavingsAccountRequest() { Basis = basis }
            : null;

        if (!accounts.TryGetValue(number, out BankAccount? account))
        {
            accounts.Add(number, new BankAccount(name, kind, settings));
        }
        else if (account.Kind is null && kind is not null)
        {
            accounts[number] = account with { Kind = kind, Settings = settings };
        }
    }

    private static string? FindKind(string number, string name, string cardName)
    {
        if (FindKind(number) is { } kind)
        {
            return kind;
        }

        if (BrokerageName().IsMatch(name))
        {
            return AccountKinds.BROKERAGE;
        }

        return CreditName().IsMatch(name) || CreditName().IsMatch(cardName) ? AccountKinds.CREDIT : null;
    }

    // У покупки по карте номер в описании принадлежит магазину, поэтому учитываются только операции без кода торговой точки.
    private static string? FindCounterparty(string description, string account, string? mcc)
    {
        return mcc is not null
            ? null
            : AccountReference().Matches(description).Select(match => match.Groups[1].Value).FirstOrDefault(number => number != account);
    }

    private static Dictionary<string, string> GetColumns(IReadOnlyDictionary<string, string> cells)
    {
        Dictionary<string, string> columns = [];
        foreach ((string column, string name) in cells)
        {
            columns.TryAdd(name, column);
        }

        return _requiredColumns.All(columns.ContainsKey)
            ? columns
            : throw new StatementFormatException(ApiTexts.STATEMENT_NOT_ALFA_BANK);
    }

    private static StatementOperation ParseOperation(Dictionary<string, string> row, int number, Dictionary<string, int> repeats)
    {
        string account = GetRequired(row, ACCOUNT_NUMBER, number);
        string description = row.GetValueOrDefault(DESCRIPTION, string.Empty);
        string? card = row.GetValueOrDefault(CARD_NUMBER);
        string? category = row.GetValueOrDefault(CATEGORY);
        DateOnly date = ParseDate(GetRequired(row, DATE, number), number);
        decimal amount = ParseAmount(GetRequired(row, AMOUNT, number), number);
        string? mcc = ParseMcc(row.GetValueOrDefault(MCC), number);
        OperationKind kind = GetRequired(row, KIND, number) switch
        {
            KIND_EXPENSE => OperationKind.Expense,
            KIND_INCOME => OperationKind.Income,
            _ => throw new StatementFormatException(ApiTexts.STATEMENT_ROW_INVALID, number),
        };

        return new StatementOperation(
            CreateKey(FormattableString.Invariant($"{account}|{date:yyyy-MM-dd}|{kind}|{amount:F2}|{mcc}|{card}|{description}"), repeats),
            account,
            kind,
            date,
            amount,
            mcc,
            GetTitle(description, card is not null),
            category is null || _emptyCategories.Contains(category) ? null : category,
            IsPending(row.GetValueOrDefault(STATUS)),
            FindCounterparty(description, account, mcc))
        {
            Row = CreateRow(row, description),
        };
    }

    // Эти данные только показываются, поэтому из-за непонятного значения файл не отклоняется.
    private static StatementRowText CreateRow(Dictionary<string, string> row, string description)
    {
        string text = Spaces().Replace(WebUtility.HtmlDecode(description), " ").Trim();
        string? comment = Cut(row.GetValueOrDefault(COMMENT), BudgetLimits.STATEMENT_TEXT_MAX_LENGTH);
        (string? contractNumber, DateOnly? contractDate) = FindContract(text);
        if (contractNumber is null && comment is not null)
        {
            (contractNumber, contractDate) = FindContract(comment);
        }

        return new StatementRowText()
        {
            AccountName = GetName(ACCOUNT_NAME),
            PostedOn = ParseOptionalDate(row.GetValueOrDefault(POSTED_DATE), DATE_FORMAT),
            Currency = GetName(CURRENCY)!,
            Description = Cut(text, BudgetLimits.STATEMENT_TEXT_MAX_LENGTH),
            CardName = GetName(CARD_NAME),
            CardNumber = GetName(CARD_NUMBER),
            Status = GetName(STATUS),
            Category = GetName(CATEGORY),
            Cashback = ParseCashback(row.GetValueOrDefault(CASHBACK)),
            CashbackUnit = GetName(CASHBACK_UNIT),
            Comment = comment,
            ContractNumber = contractNumber,
            ContractDate = contractDate,
        };

        string? GetName(string column)
        {
            return Cut(row.GetValueOrDefault(column), BudgetLimits.STATEMENT_NAME_MAX_LENGTH);
        }
    }

    // Возвращает номер договора и день его заключения, если они названы в тексте.
    internal static (string? Number, DateOnly? Date) FindContract(string text)
    {
        Match match = Contract().Match(text);

        return match.Success && match.Groups[1].Length <= BudgetLimits.CONTRACT_NUMBER_MAX_LENGTH
            ? (match.Groups[1].Value, ParseOptionalDate(match.Groups[2].Value, match.Groups[2].Value.Contains('.') ? CONTRACT_LONG_DATE_FORMAT : CONTRACT_DATE_FORMAT))
            : (null, null);
    }

    private static string? Cut(string? text, int length)
    {
        string trimmed = text?.Trim() ?? string.Empty;

        return trimmed.Length == 0 ? null : trimmed[..Math.Min(trimmed.Length, length)];
    }

    private static DateOnly? ParseOptionalDate(string? text, string format)
    {
        return DateOnly.TryParseExact(text, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date) ? date : null;
    }

    private static decimal? ParseCashback(string? text)
    {
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value) && Math.Abs(value) <= BudgetLimits.AMOUNT_MAX
            ? decimal.Round(value, BudgetLimits.AMOUNT_SCALE)
            : null;
    }

    /*
     * Номера операции в выписке нет, поэтому её определяют все данные вместе. Две одинаковые покупки за день
     * различает порядковый номер повтора. Хранится только хеш: в данных есть номер счёта.
     */
    private static string CreateKey(string data, Dictionary<string, int> repeats)
    {
        int repeat = repeats.GetValueOrDefault(data);
        repeats[data] = repeat + 1;

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{nameof(Bank.AlfaBank)}|{data}|{repeat}")));
    }

    private static string GetRequired(Dictionary<string, string> row, string column, int number)
    {
        return row.GetValueOrDefault(column) ?? throw new StatementFormatException(ApiTexts.STATEMENT_ROW_INVALID, number);
    }

    private static DateOnly ParseDate(string text, int number)
    {
        return DateOnly.TryParseExact(text, DATE_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date
            : throw new StatementFormatException(ApiTexts.STATEMENT_ROW_INVALID, number);
    }

    // Excel хранит числа двоичными дробями, и 1234,56 может записать как 1234,5599999999999.
    private static decimal ParseAmount(string text, int number)
    {
        bool isParsed = decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value);
        decimal amount = decimal.Round(value, BudgetLimits.AMOUNT_SCALE);

        return isParsed && amount is > 0 and <= BudgetLimits.AMOUNT_MAX && Math.Abs(amount - value) < ROUNDING_ERROR
            ? amount
            : throw new StatementFormatException(ApiTexts.STATEMENT_ROW_INVALID, number);
    }

    // Код записан числом, поэтому без ведущего нуля: 742 вместо 0742.
    private static string? ParseMcc(string? text, int number)
    {
        if (text is null)
        {
            return null;
        }

        bool isParsed = decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value);
        string code = value.ToString("0000", CultureInfo.InvariantCulture);

        return isParsed && decimal.IsInteger(value) && MccCode.IsValid(code)
            ? code
            : throw new StatementFormatException(ApiTexts.STATEMENT_ROW_INVALID, number);
    }

    [GeneratedRegex(@"^\d{6}\++\d{4}\s+")]
    private static partial Regex CardPrefix();

    [GeneratedRegex(@"\s+\d{2}\.\d{2}\.\d{2}\s.*$")]
    private static partial Regex CardSuffix();

    [GeneratedRegex(@"\s+(со|на)\s+счета?\s+\d{20}.*$")]
    private static partial Regex AccountNumbers();

    // Двадцать цифр бывают и у номера начисления, поэтому перед номером счёта нужно слово «счёт».
    [GeneratedRegex(@"\bсч[её]та?\s*№?\s*(\d{20})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex AccountReference();

    // В номере договора есть хотя бы одна цифра. День заключения записан слитно, например 010224, или через точки.
    [GeneratedRegex(@"\bдог(?:\.|овор[а-я]*)\s*(?:№\s*|N\s+)?((?=\S*\d)[\w/-]{5,})(?:\s+от\s+(\d{6}|\d{2}\.\d{2}\.\d{4})\b)?", RegexOptions.IgnoreCase)]
    private static partial Regex Contract();

    [GeneratedRegex(@"между своими счетами|копилк[аиу]|брокерского сч[её]та", RegexOptions.IgnoreCase)]
    private static partial Regex OwnTransfer();

    [GeneratedRegex(@"брокерского сч[её]та", RegexOptions.IgnoreCase)]
    private static partial Regex BrokerageTransfer();

    [GeneratedRegex(@"исполнение поручений на сделки", RegexOptions.IgnoreCase)]
    private static partial Regex Trade();

    [GeneratedRegex(@"\bпогашение\s+(ОД|основного\s+долга)\b", RegexOptions.IgnoreCase)]
    private static partial Regex RepaymentRecord();

    [GeneratedRegex(@"брокер", RegexOptions.IgnoreCase)]
    private static partial Regex BrokerageName();

    [GeneratedRegex(@"кредит|без\s*(%|процент)", RegexOptions.IgnoreCase)]
    private static partial Regex CreditName();

    [GeneratedRegex(@"^\s*выплата\s+процентов\s+на\s+(\w+)\s+остаток", RegexOptions.IgnoreCase)]
    private static partial Regex Interest();

    [GeneratedRegex(@"\bза\s+(\d{2}\.\d{4})\b", RegexOptions.IgnoreCase)]
    private static partial Regex InterestMonth();

    [GeneratedRegex(@"\bставке\s+(\d{1,2}(?:[.,]\d{1,2})?)\s*%", RegexOptions.IgnoreCase)]
    private static partial Regex InterestRate();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
