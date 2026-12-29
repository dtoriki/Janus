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
 * 5. Поступление по договору остаётся доходом, пока пользователь не укажет счёт отправителя, а затем загружается переводом с него.
 * 6. Договор можно указать при загрузке. Счёт, вместо номера которого банк назвал договор, узнан по нему.
 */

using System.Net;
using System.Net.Http.Json;
using Janus.Api.Statements;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementBrokerageTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string BROKERAGE_NUMBER = "30601810000000004321";
    private const string OTHER_BROKERAGE_NUMBER = "30601810000000008765";

    private const string CONTRACT = "1234567";
    private const string REFUND = $"Возврат средств по дог. N {CONTRACT} от 01.02.2024. Без НДС";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _numbered = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = $"Перечисление средств со счета {StatementFile.ACCOUNT} на счет {BROKERAGE_NUMBER}",
        Amount = "500",
    };

    private static readonly StatementRow _returned = _numbered with
    {
        Category = "Инвестиции",
        Description = "Вход. перевод от клиента Альфа-Банка",
        Amount = "40",
        Kind = "Пополнение",
        Comment = REFUND,
    };

    // Вместо номера счёта банк назвал договор.
    private static readonly StatementRow _fund = _numbered with { Account = CONTRACT, AccountName = "Копилка", Description = "Покупка паёв", Amount = "15" };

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
     * Этот тест проверяет, что поступление по договору остаётся доходом, хотя брокерский счёт один: отправителя называет только пользователь.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsIncome_UntilAccountIsChosen()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, [CreateAccount(), CreateBrokerage(BROKERAGE_NUMBER)], cancellationToken, _numbered, _returned);

        // Assert
        Assert.Equal(OperationKind.Income, (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Amount == 40m).Kind);
    }

    /*
     * Этот тест проверяет, с какого счёта загружено новое поступление после того, как для договора указали один из двух счетов.
     * Поступление по другому договору остаётся доходом.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("4321", "1234567", "4321")]
    [InlineData("8765", "1234567", "8765")]
    [InlineData("4321", "7654321", null)]
    public async Task Import_UsesChosenAccount_ForContract(string chosen, string contract, string? expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportAccountRequest known = await ImportReturnedAsync(api, cancellationToken);
        await ChooseSourceAsync(api, chosen, cancellationToken);
        StatementRow next = _returned with { Amount = "45", Comment = REFUND.Replace("1234567", contract, StringComparison.Ordinal) };

        // Act
        await ImportAsync(api, [known], cancellationToken, next);

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Amount == 45m);
        Assert.Equal(expected, operation.IsTransfer ? accounts.Single(account => account.Id == operation.AccountId).BankAccountDigits : null);
    }

    /*
     * Этот тест проверяет, что поступление по договору, указанному в настройках счёта, уже при первой загрузке стало переводом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksIncome_ByContractOfAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveAccountRequest savings = new() { Name = "Копилка", ContractNumbers = ["1234567"] };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, savings);

        // Act
        ImportResult result = await ImportAsync(api, [CreateAccount()], cancellationToken, _returned);

        // Assert
        Assert.Equal(1, result.TransferCount);
    }

    /*
     * Этот тест проверяет, что договор, указанный при загрузке, действует уже для этой выписки: поступление стало переводом с нового счёта.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksIncome_ByContractOfRequest()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, [CreateAccount(), CreateFund()], cancellationToken, _returned, _fund);

        // Assert
        Assert.Equal(1, result.TransferCount);
    }

    /*
     * Этот тест проверяет, что договоры из запроса заменяют прежние, а null оставляет их.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(null, CONTRACT)]
    [InlineData("7654321", "7654321")]
    public async Task Import_SavesContracts(string? contract, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateFund()], cancellationToken, _fund);
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        ImportAccountRequest known = CreateFund() with { AccountId = accounts.Single().Id, ContractNumbers = contract is null ? null : [contract] };

        // Act
        await ImportAsync(api, [known], cancellationToken, _fund);

        // Assert
        accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        Assert.Equal([expected], accounts.Single().ContractNumbers);
    }

    /*
     * Этот тест проверяет, что счёт узнан по договору, хотя последние цифры номера у него не указаны.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_FindsAccount_ByContract()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await CreateContractAccountAsync(api, cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(_fund) };

        // Act
        StatementPreview preview = await PostAsync<StatementPreview>(api, $"{URI}/preview", request, cancellationToken);

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        Assert.Equal(accounts.Single().Id, preview.Accounts.Single().AccountId);
    }

    /*
     * Этот тест проверяет, что загрузка отклонена, если договор записан с ошибкой, указан у двух счетов загрузки или уже принадлежит другому счёту.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12", null, false)]
    [InlineData("7654321", "7654321", false)]
    [InlineData(CONTRACT, null, true)]
    public async Task Import_RefusesContract(string first, string? second, bool isTaken)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        if (isTaken)
        {
            await CreateContractAccountAsync(api, cancellationToken);
        }

        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(_returned, _fund),
            Today = _today,
            Accounts = [CreateAccount() with { ContractNumbers = second is null ? null : [second] }, CreateFund() with { ContractNumbers = [first] }],
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что остальные поступления по договору, загруженные раньше доходом, при повторной загрузке становятся переводами.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksStoredIncome_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow other = _returned with { Amount = "45" };
        ImportAccountRequest known = await ImportReturnedAsync(api, cancellationToken, other);
        await ChooseSourceAsync(api, "4321", cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, [known], cancellationToken, _returned, other);

        // Assert
        Assert.Equal(new ImportResult(0, 2, 0) { TransferCount = 1 }, result);
    }

    /*
     * Этот тест проверяет, что перевод, введённый вручную до загрузки, узнан по счёту договора и не повторяется.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_AdoptsManualTransfer_OfContract()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportAccountRequest known = await ImportReturnedAsync(api, cancellationToken);
        OperationDetails transfer = await ChooseSourceAsync(api, "4321", cancellationToken);
        await api.CreateOperationAsync(CreateTransfer(transfer, transfer.AccountId) with { Amount = 45m }, cancellationToken);

        // Act
        await ImportAsync(api, [known], cancellationToken, _returned with { Amount = "45" });

        // Assert
        Assert.Single(await GetOperationsAsync(api, cancellationToken), operation => operation.Amount == 45m);
    }

    /*
     * Этот тест проверяет, что счёт, с которого пришли деньги по договору, не предлагается для погашения.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsNoCard_ForSourceOfContract()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportReturnedAsync(api, cancellationToken);
        OperationDetails transfer = await ChooseSourceAsync(api, "4321", cancellationToken);

        // Act
        OperationCard card = await api.GetAsync<OperationCard>($"/api/operations/{transfer.Id}", cancellationToken);

        // Assert
        Assert.Null(card.ContractAccountId);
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

    // Создаёт обычный и два брокерских счёта и загружает поступление. Возвращает обычный счёт для следующих загрузок.
    private static async Task<ImportAccountRequest> ImportReturnedAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] others)
    {
        foreach (string number in new[] { BROKERAGE_NUMBER, OTHER_BROKERAGE_NUMBER })
        {
            SaveAccountRequest request = new SaveBrokerageAccountRequest() { Name = number, Bank = Bank.AlfaBank, BankAccountDigits = number[^4..] };
            using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, request);
            response.EnsureSuccessStatusCode();
        }

        await ImportAsync(api, [CreateAccount()], cancellationToken, [_returned, .. others]);
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);

        return CreateAccount() with { AccountId = accounts.Single(account => account is not BrokerageAccountDetails).Id, Name = null };
    }

    // Делает поступление переводом с выбранного счёта, как в окне операции.
    private static async Task<OperationDetails> ChooseSourceAsync(ApiFixture api, string digits, CancellationToken cancellationToken)
    {
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
        OperationDetails income = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Amount == 40m);
        SaveOperationRequest request = CreateTransfer(income with { TargetAccountId = income.AccountId }, accounts.Single(account => account.BankAccountDigits == digits).Id);
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{income.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();

        return (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Amount == 40m);
    }

    private static SaveOperationRequest CreateTransfer(OperationDetails operation, Guid sourceId)
    {
        return new SaveOperationRequest()
        {
            Kind = OperationKind.Transfer,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = sourceId,
            TargetAccountId = operation.TargetAccountId,
            Title = operation.Title,
        };
    }

    private static async Task CreateContractAccountAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        SaveAccountRequest request = new() { Name = "Копилка", ContractNumbers = [CONTRACT] };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    private static ImportAccountRequest CreateFund()
    {
        return new ImportAccountRequest() { Number = CONTRACT, Name = "Копилка", Balance = 0m, ContractNumbers = [CONTRACT] };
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
