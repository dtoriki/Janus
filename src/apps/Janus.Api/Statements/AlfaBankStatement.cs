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
    private const string CARD_NUMBER = "Номер карты";
    private const string DESCRIPTION = "Описание операции";
    private const string AMOUNT = "Сумма";
    private const string CURRENCY = "Валюта";
    private const string STATUS = "Статус";
    private const string CATEGORY = "Категория";
    private const string MCC = "MCC код";
    private const string KIND = "Тип";

    private const string STATUS_PENDING = "В обработке";
    private const string KIND_EXPENSE = "Списание";
    private const string KIND_INCOME = "Пополнение";
    private const string DATE_FORMAT = "dd.MM.yyyy";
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
        Dictionary<string, string> accountNames = [];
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
            accountNames.TryAdd(operation.AccountNumber, row.GetValueOrDefault(ACCOUNT_NAME, string.Empty));
            operations.Add(operation);
        }

        return operations.Count == 0
            ? throw new StatementFormatException(columns is null ? ApiTexts.STATEMENT_UNREADABLE : ApiTexts.STATEMENT_EMPTY)
            : new BankStatement(accountNames, operations, foreignCount);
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
            row.GetValueOrDefault(STATUS) == STATUS_PENDING);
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

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
