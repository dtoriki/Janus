/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы RepaymentLinker и BudgetWriter через API бюджета: пользователь называет погашением расход кредитного счёта.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Без номера договора погашение не определяется, пока его не отметил пользователь, а покупка остаётся расходом.
 * 2. Списание с карты, поступление на кредитку и запись о погашении становятся одной операцией.
 * 3. Запись присоединяется к погашению того же дня или ближайших прошлых дней, в том числе по частям.
 * 4. Запись без поступления из общего набора остаётся расходом, а отмеченная сама по себе становится погашением.
 * 5. Долг, указанный при создании счёта, не меняется, а записи после создания его больше не увеличивают.
 * 6. Повторная загрузка ничего не добавляет.
 * 7. Поступление из общего набора, для которого нет списания с выбранного счёта, остаётся доходом.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class RepaymentRecordsTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string RECORD_TITLE = "Погашение ОД Дог. 1";

    // Счета в тестах создаются сегодня, поэтому операция следующего года сделана после их создания.
    private static readonly DateOnly _today = new(DateTime.UtcNow.Year + 1, 12, 27);

    private static readonly StatementRow _paid = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Перевод средств с доп. счетов для погаш. задолж.",
        Amount = "500",
    };

    private static readonly StatementRow _received = _paid with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    private static readonly StatementRow _record = _paid with { Account = StatementFile.OTHER_ACCOUNT, Description = RECORD_TITLE };

    private static readonly StatementRow _purchase = new() { Account = StatementFile.OTHER_ACCOUNT, Amount = "800" };

    /*
     * Этот тест проверяет, что без номера договора импорт не называет погашением ни одну из трёх строк банка: это делает пользователь.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_DoesNotGuessRepayment()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _paid, _received, _record);

        // Assert
        Assert.DoesNotContain(await GetOperationsAsync(api, cancellationToken), operation => operation.Kind == OperationKind.Transfer);
    }

    /*
     * Этот тест проверяет, что три строки банка об одном погашении стали одним переводом на кредитный счёт, а покупка осталась расходом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_CountsRepaymentOnce()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record, _purchase);

        // Act
        await RepayAsync(api, isForAll: false, cancellationToken);

        // Assert
        Guid cardId = await FindIdAsync(api, StatementFile.OTHER_ACCOUNT, cancellationToken);
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        Assert.Equal(
            [(OperationKind.Expense, 800m, null), (OperationKind.Transfer, 500m, cardId)],
            operations.Select(operation => (operation.Kind, operation.Amount, operation.TargetAccountId)).Order());
    }

    /*
     * Этот тест проверяет, к каким погашениям присоединяются записи. Слева суммы и дни поступлений, справа — записей,
     * последнее число — сколько записей осталось расходами.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("500@20", "500@20", 0)]
    [InlineData("500@20 700@20", "700@20 500@20", 0)]
    [InlineData("500@19 500@20", "500@20 500@20", 0)]
    [InlineData("500@17", "500@20", 0)]
    [InlineData("500@16 500@20", "500@20 500@20", 1)]
    [InlineData("500@21 500@20", "500@20 500@20", 1)]
    [InlineData("500@20", "500@20 501@20", 1)]
    public async Task Update_JoinsAllRecords(string received, string records, int expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, [_paid with { Amount = "1" }, .. CreateRows(received, _received), .. CreateRows(records, _record)]);

        // Act
        await RepayAsync(api, isForAll: true, cancellationToken);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Count(operation => operation.Title == RECORD_TITLE));
    }

    /*
     * Этот тест проверяет, что погашение, которое банк разделил на две записи, посчитано один раз уже при загрузке.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_JoinsParts_ToOneTransfer()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow transfer = _paid with { Description = "Между своими счетами" };

        // Act
        await ImportAsync(
            api,
            cancellationToken,
            transfer,
            transfer with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение" },
            _record with { Amount = "400" },
            _record with { Amount = "100" });

        // Assert
        Assert.Equal(500m, (await GetOperationsAsync(api, cancellationToken)).Sum(operation => operation.Amount));
    }

    /*
     * Этот тест проверяет, что запись, рядом с которой поступления нет, сама становится погашением.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ConvertsRecord_WithoutPayment()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid with { Amount = "1" }, _record);
        Guid sourceId = await FindIdAsync(api, StatementFile.ACCOUNT, cancellationToken);
        Guid cardId = await FindIdAsync(api, StatementFile.OTHER_ACCOUNT, cancellationToken);

        // Act
        await RepayAsync(api, isForAll: false, cancellationToken);

        // Assert
        OperationDetails repayment = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Transfer);
        Assert.Equal((sourceId, cardId, 500m), (repayment.AccountId, repayment.TargetAccountId!.Value, repayment.Amount));
    }

    /*
     * Этот тест проверяет, что остаток карты и долг, указанные при загрузке, прежние, есть у записи поступление или нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("500")]
    [InlineData("1")]
    public async Task Update_KeepsEnteredBalances(string receivedAmount)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow received = _received with { Amount = receivedAmount, Date = "20.12.2024" };
        await ImportAsync(api, cancellationToken, received, _record with { Date = "20.12.2024" }, _paid with { Amount = "1", Date = "20.12.2024" });

        // Act
        await RepayAsync(api, isForAll: false, cancellationToken);

        // Assert
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        Assert.Equal([0m, 0m], accounts.Select(account => account.Balance));
    }

    /*
     * Этот тест проверяет, что запись из следующей выписки больше не увеличивает долг: остаётся покупка за вычетом погашения.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_CorrectsDebt_AfterAccountIsCreated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid with { Date = "01.01.2024" }, _received with { Date = "01.01.2024" });
        string date = FormattableString.Invariant($"{_today:dd.MM.yyyy}");
        await ImportAsync(
            api, cancellationToken, _paid with { Date = date }, _received with { Date = date }, _record with { Date = date }, _purchase with { Date = date });

        // Act
        await RepayAsync(api, isForAll: false, cancellationToken);

        // Assert
        Assert.Equal(-300m, (await GetAccountsAsync(api, cancellationToken)).OfType<CreditAccountDetails>().Single().Balance);
    }

    /*
     * Этот тест проверяет, что повторная загрузка узнаёт все строки погашения.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("500")]
    [InlineData("1")]
    public async Task Import_AddsNothing_AfterRepayment(string receivedAmount)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow[] rows = [_paid, _received with { Amount = receivedAmount }, _record];
        await ImportAsync(api, cancellationToken, rows);
        await RepayAsync(api, isForAll: true, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, cancellationToken, rows);

        // Assert
        Assert.Equal(new ImportResult(0, 3, 0), result);
    }

    /*
     * Этот тест проверяет, что поступление без списания с выбранного счёта осталось доходом: возврат банка — не погашение.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_KeepsIncome_WithoutPayment()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await RepayWithRefundAsync(api, cancellationToken);

        // Assert
        Assert.Equal(
            [(OperationKind.Income, 700m), (OperationKind.Transfer, 500m)],
            (await GetOperationsAsync(api, cancellationToken)).Select(operation => (operation.Kind, operation.Amount)).Order());
    }

    /*
     * Этот тест проверяет, что запись узнана и после того, как её поступление стало переводом вместе со списанием из следующей выписки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KnowsRecord_AfterIncomeIsMerged()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow[] rows = await RepayWithRefundAsync(api, cancellationToken);
        StatementRow payment = _paid with { Amount = "700" };
        await ImportAsync(api, cancellationToken, payment);
        OperationDetails income = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Income);
        await RepayAsync(api, income, isForAll: false, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, cancellationToken, [.. rows, payment]);

        // Assert
        Assert.Equal(new ImportResult(0, 6, 0), result);
    }

    // Загружает погашение с карты и поступление, которого на карте нет, и отмечает все записи о них.
    private static async Task<StatementRow[]> RepayWithRefundAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        // Список операций начинается с поздних, поэтому первой отмечается запись о погашении с карты.
        StatementRow[] rows =
        [
            _paid with { Date = "22.12.2026" },
            _received with { Date = "22.12.2026" },
            _record with { Date = "22.12.2026" },
            _received with { Amount = "700" },
            _record with { Amount = "700" },
        ];
        await ImportAsync(api, cancellationToken, rows);
        await RepayAsync(api, isForAll: true, cancellationToken);

        return rows;
    }

    // Называет первую запись о погашении погашением кредитного счёта с обычного.
    private static async Task RepayAsync(ApiFixture api, bool isForAll, CancellationToken cancellationToken)
    {
        OperationDetails record = (await GetOperationsAsync(api, cancellationToken)).First(operation => operation.Title == RECORD_TITLE);

        await RepayAsync(api, record, isForAll, cancellationToken);
    }

    // Называет погашением запись или поступление кредитного счёта.
    private static async Task RepayAsync(ApiFixture api, OperationDetails record, bool isForAll, CancellationToken cancellationToken)
    {
        SaveOperationRequest request = new()
        {
            Kind = OperationKind.Transfer,
            Date = record.Date,
            Amount = record.Amount,
            AccountId = await FindIdAsync(api, StatementFile.ACCOUNT, cancellationToken),
            TargetAccountId = record.AccountId,
            Title = record.Title,
            ApplyTransferToSameTitle = isForAll,
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{record.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    // Счета создаются при первой загрузке с нулевым остатком: обычный и кредитный.
    private static async Task<ImportResult> ImportAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(rows),
            Today = _today,
            Accounts = rows
                .Select(row => row.Account!)
                .Distinct()
                .Select(number => CreateAccount(number, accounts.FirstOrDefault(account => account.BankAccountDigits == number[^4..])?.Id))
                .ToArray(),
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ImportResult>(cancellationToken))!;
    }

    private static ImportAccountRequest CreateAccount(string number, Guid? accountId)
    {
        return new ImportAccountRequest()
        {
            Number = number,
            AccountId = accountId,
            Name = accountId is null ? number : null,
            Balance = accountId is null ? 0m : null,
            Settings = accountId is null && number == StatementFile.OTHER_ACCOUNT
                ? new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 1000m, Today = _today }
                : null,
        };
    }

    // Разбирает запись вида «500@20 700@21»: суммы и дни декабря.
    private static StatementRow[] CreateRows(string rows, StatementRow row)
    {
        return rows
            .Split(' ')
            .Select(item => item.Split('@'))
            .Select(item => row with { Amount = item[0], Date = $"{item[1]}.12.2026" })
            .ToArray();
    }

    private static async Task<Guid> FindIdAsync(ApiFixture api, string number, CancellationToken cancellationToken)
    {
        return (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == number[^4..]).Id;
    }

    private static Task<OperationDetails[]> GetOperationsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<OperationDetails[]>("/api/operations?from=2024-01-02&to=2099-12-31", cancellationToken);
    }

    private static Task<AccountDetails[]> GetAccountsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<AccountDetails[]>("/api/accounts?on=2099-12-31", cancellationToken);
    }
}
