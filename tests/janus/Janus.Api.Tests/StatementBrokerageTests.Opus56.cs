/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы AlfaBankStatement, StatementImporter и TransferLinker: брокерские счета в выписке.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Брокерский счёт узнан по номеру или названию, в том числе если от него известен только номер.
 * 2. Новый брокерский счёт создаётся при загрузке, переводы на него связаны, свободные деньги совпадают с указанными.
 * 3. Перевод без номера попадает на брокерский счёт, только если такой счёт один.
 * 4. В «Потоке» пополнение брокерского счёта не входит в расходы.
 */

using System.Net.Http.Json;
using Janus.Api.Statements;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementBrokerageTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string BROKERAGE_NUMBER = "30601810000000004321";
    private const string OTHER_BROKERAGE_NUMBER = "30601810000000008765";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _numbered = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = $"Перечисление средств со счета {StatementFile.ACCOUNT} на счет {BROKERAGE_NUMBER}",
        Amount = "500",
    };

    private static readonly StatementRow _unnumbered = _numbered with { Description = "Пополнение брокерского счета", Amount = "70" };

    /*
     * Этот тест проверяет, что вид счёта выписки узнан по номеру или названию.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(BROKERAGE_NUMBER, "Счёт", "Карта", AccountKinds.BROKERAGE)]
    [InlineData(StatementFile.ACCOUNT, "Брокерский счёт", "Карта", AccountKinds.BROKERAGE)]
    [InlineData(StatementFile.ACCOUNT, "Счёт", "Кредитная карта", AccountKinds.CREDIT)]
    [InlineData(StatementFile.ACCOUNT, "Счёт", "Карта", null)]
    public void Parse_RecognizesKind(string number, string name, string cardName, string? expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Account = number, AccountName = name, CardName = cardName });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(expected, statement.Accounts[number].Kind);
    }

    /*
     * Этот тест проверяет, что счёт, на который переводили деньги, до загрузки показан как брокерский.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_RecognizesCounterparty()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(_numbered, _numbered) };

        // Act
        StatementPreview preview = await PostAsync<StatementPreview>(api, $"{URI}/preview", request, cancellationToken);

        // Assert
        Assert.Equal(
            [new StatementAccount(BROKERAGE_NUMBER, string.Empty, 2, 1000m, 0m, null, AccountKinds.BROKERAGE)],
            preview.Counterparties);
    }

    /*
     * Этот тест проверяет, что брокерский счёт создан, а свободные деньги равны указанным, хотя на счёт были переводы.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_CreatesBrokerageAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, [CreateAccount(), CreateBrokerage(BROKERAGE_NUMBER)], cancellationToken, _numbered);

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        Assert.Equal([("Брокерский", 30m)], accounts.OfType<BrokerageAccountDetails>().Select(account => (account.Name, account.Balance)));
    }

    /*
     * Этот тест проверяет, что пополнение без номера счёта становится переводом, если брокерский счёт один.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(new[] { BROKERAGE_NUMBER }, OperationKind.Transfer)]
    [InlineData(new[] { BROKERAGE_NUMBER, OTHER_BROKERAGE_NUMBER }, OperationKind.Expense)]
    [InlineData(new string[0], OperationKind.Expense)]
    public async Task Import_LinksTransferWithoutNumber_ToOnlyBrokerage(string[] numbers, OperationKind expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow[] numbered = numbers
            .Select(number => _numbered with { Description = _numbered.Description!.Replace(BROKERAGE_NUMBER, number, StringComparison.Ordinal) })
            .ToArray();

        // Act
        await ImportAsync(api, [CreateAccount(), .. numbers.Select(CreateBrokerage)], cancellationToken, [.. numbered, _unnumbered]);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Amount == 70m).Kind);
    }

    /*
     * Этот тест проверяет, что пополнение без номера, загруженное раньше, становится переводом на счёт, который появился позже.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksStoredTransfer_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount()], cancellationToken, _numbered, _unnumbered);
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        ImportAccountRequest known = CreateAccount() with { AccountId = accounts.Single().Id, Name = null };

        // Act
        ImportResult result = await ImportAsync(api, [known, CreateBrokerage(BROKERAGE_NUMBER)], cancellationToken, _numbered, _unnumbered);

        // Assert
        Assert.Equal(new ImportResult(0, 2, 0) { TransferCount = 2 }, result);
    }

    /*
     * Этот тест проверяет, что пополнение брокерского счёта в «Потоке» показано отдельно и расходом не считается.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Flow_ShowsBrokerageTransfer()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(), CreateBrokerage(BROKERAGE_NUMBER)], cancellationToken, _numbered, _unnumbered);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal((0, new AccountKindFlow(AccountKinds.BROKERAGE, 0m, 570m, IsOwnMoney: true)), (report.Expenses.Count, report.AccountKinds.Single()));
    }

    private static ImportAccountRequest CreateAccount()
    {
        return new ImportAccountRequest() { Number = StatementFile.ACCOUNT, Name = "Карта", Balance = 1000m };
    }

    private static ImportAccountRequest CreateBrokerage(string number)
    {
        return new ImportAccountRequest()
        {
            Number = number,
            Name = "Брокерский",
            Balance = 30m,
            Settings = new SaveBrokerageAccountRequest() { Name = "Брокерский" },
        };
    }

    private static Task<ImportResult> ImportAsync(
        ApiFixture api,
        ImportAccountRequest[] accounts,
        CancellationToken cancellationToken,
        params StatementRow[] rows)
    {
        ImportStatementRequest request = new() { File = StatementFile.Create(rows), Today = _today, Accounts = accounts };

        return PostAsync<ImportResult>(api, URI, request, cancellationToken);
    }

    private static async Task<TResult> PostAsync<TResult>(ApiFixture api, string uri, object request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, uri, cancellationToken, request);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<TResult>(cancellationToken))!;
    }

    private static Task<OperationDetails[]> GetOperationsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<OperationDetails[]>("/api/operations?from=2026-12-01&to=2026-12-31", cancellationToken);
    }
}
