/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы StatementImporter, TransferLinker и RepaymentLinker: погашения, которые импорт находит сам.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Списание, поступление и запись о погашении с одним договором, днём и суммой становятся одним погашением.
 * 2. Если не хватает поступления или суммы не сходятся, строки остаются расходами и доходами.
 * 3. Погашение с другой карты и погашение, разделённое банком на части, тоже находятся.
 * 4. Операции, изменённые пользователем, не присоединяются, а загруженные раньше узнаются при повторной загрузке.
 * 5. Перевод с кредитки на кредитку — погашение: записи о нём с обеих карт присоединяются, а комиссия остаётся расходом.
 * 6. Договор, о котором банк пишет на двух картах, не определяет счёт.
 * 7. Счёт и карта, загруженные по очереди, дают то же погашение при любом порядке.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementRepaymentsTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string THIRD_ACCOUNT = "40817810000000009012";

    private static readonly DateOnly _today = new(DateTime.UtcNow.Year + 1, 12, 27);

    private static readonly StatementRow _paid = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Перевод для погаш. задолж. Дог. ABC0000001 от 010224",
        Amount = "500",
    };

    private static readonly StatementRow _received = _paid with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    private static readonly StatementRow _record = _paid with { Account = StatementFile.OTHER_ACCOUNT, Description = "Погашение ОД Дог. ABC0000001 от 010224" };

    /*
     * Этот тест проверяет, сколько операций и переводов осталось после загрузки списания, поступления и записей с такими суммами.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("500", "500", "500", 1, 1)]
    [InlineData("500", "500", "400 100", 1, 1)]
    [InlineData("500", "500", "400", 2, 1)]
    [InlineData("500", null, "500", 2, 0)]
    [InlineData(null, "500", "500", 2, 0)]
    [InlineData("500", "501", "500", 3, 0)]
    public async Task Import_FindsRepayment_WhenRowsMatch(string? paid, string? received, string records, int expectedCount, int expectedTransfers)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow[] rows =
        [
            .. paid is null ? [] : new[] { _paid with { Amount = paid } },
            .. received is null ? [] : new[] { _received with { Amount = received } },
            .. records.Split(' ').Select(amount => _record with { Amount = amount }),
        ];

        // Act
        await ImportAsync(api, cancellationToken, rows);

        // Assert
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        Assert.Equal(
            (expectedCount, expectedTransfers),
            (operations.Length, operations.Count(operation => operation.Kind == OperationKind.Transfer)));
    }

    /*
     * Этот тест проверяет, что погашение с другой кредитной карты стало переводом между картами.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_FindsRepayment_FromOtherCard()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _paid with { Account = THIRD_ACCOUNT }, _received, _record);

        // Assert
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        Assert.Equal(
            (THIRD_ACCOUNT, StatementFile.OTHER_ACCOUNT),
            (accounts.Single(account => account.Id == operation.AccountId).Name, accounts.Single(account => account.Id == operation.TargetAccountId).Name));
    }

    /*
     * Этот тест проверяет, что перевод с одной кредитки на другую стал одним погашением вместе с записями обеих карт,
     * а расходом осталась только комиссия. Порядок строк карт на это не влияет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_JoinsRecords_OfBothCards(bool isReversed)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow sent = _paid with { Account = THIRD_ACCOUNT, Description = "Между своими счетами" };
        StatementRow[] rows =
        [
            sent,
            sent with { Description = "Комиссия за перевод", Amount = "20" },
            sent with { Description = "Погашение ОД Дог. ABC0000002 от 010224" },
            sent with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение" },
            _record,
        ];

        // Act
        await ImportAsync(api, cancellationToken, isReversed ? rows.Reverse().ToArray() : rows);

        // Assert
        Assert.Equal(
            [(OperationKind.Expense, 20m), (OperationKind.Transfer, 500m)],
            (await GetOperationsAsync(api, cancellationToken)).Select(operation => (operation.Kind, operation.Amount)).Order());
    }

    /*
     * Этот тест проверяет, что списание из следующей выписки собрало погашение вместе с уже загруженными строками карты.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_FindsRepayment_WhenPaymentIsLoadedLater()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _received, _record);

        // Act
        await ImportAsync(api, cancellationToken, _paid);

        // Assert
        Assert.Equal([OperationKind.Transfer], (await GetOperationsAsync(api, cancellationToken)).Select(operation => operation.Kind));
    }

    /*
     * Этот тест проверяет, что повторная загрузка найденного погашения ничего не добавляет.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_AddsNothing_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record);

        // Act
        ImportResult result = await ImportAsync(api, cancellationToken, _paid, _received, _record);

        // Assert
        Assert.Equal(new ImportResult(0, 3, 0), result);
    }

    /*
     * Этот тест проверяет, что запись, которой пользователь дал категорию, осталась расходом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsRecord_ChangedByUser()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _received, _record);
        OperationDetails record = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Expense);
        SaveOperationRequest request = new()
        {
            Kind = record.Kind,
            Date = record.Date,
            Amount = record.Amount,
            AccountId = record.AccountId,
            Category = "Кредиты",
            Title = record.Title,
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{record.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();

        // Act
        await ImportAsync(api, cancellationToken, _paid);

        // Assert
        Assert.Contains(await GetOperationsAsync(api, cancellationToken), operation => operation is { Kind: OperationKind.Expense, Category: "Кредиты" });
    }

    /*
     * Этот тест проверяет, что выписки счёта и карты, загруженные по очереди, дают одно погашение с известными счетами
     * и не меняют остатки. Порядок загрузки на это не влияет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_FindsRepayment_WhenAccountsAreLoadedInTurn(bool isCardFirst)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow[][] files = [[_paid], [_received, _record]];
        foreach (StatementRow[] rows in isCardFirst ? files.Reverse() : files)
        {
            await ImportAsync(api, cancellationToken, rows);
        }

        // Act
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);

        // Assert
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        Dictionary<Guid, string> names = accounts.ToDictionary(account => account.Id, account => account.Name);
        Assert.Equal(
            [(OperationKind.Transfer, 500m, StatementFile.ACCOUNT, StatementFile.OTHER_ACCOUNT, 0m)],
            operations.Select(operation => (
                operation.Kind,
                operation.Amount,
                names[operation.AccountId],
                operation.TargetAccountId is { } id ? names[id] : string.Empty,
                accounts.Sum(account => Math.Abs(account.Balance)))));
    }

    /*
     * Этот тест проверяет, что договор, записи о котором есть на двух картах, не определяет счёт погашения.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_DoesNotChoose_BetweenTwoCards()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _paid, _received, _record, _record with { Account = THIRD_ACCOUNT });

        // Assert
        Assert.DoesNotContain(await GetOperationsAsync(api, cancellationToken), operation => operation.Kind == OperationKind.Transfer);
    }

    // Счета создаются при первой загрузке с нулевым остатком.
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
            Settings = accountId is null && number != StatementFile.ACCOUNT
                ? new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 1000m, Today = _today }
                : null,
        };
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
