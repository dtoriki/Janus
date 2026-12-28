/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы TransferLinker и StatementImporter через API бюджета: виды счетов и переводы выписки.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Кредитный счёт узнан по выписке, его условия сохраняются при загрузке.
 * 2. Расход и встречный доход на другом счёте становятся одним переводом, в том числе из разных выписок.
 * 3. Номер неизвестного счёта сохраняется, а такая операция не входит в доходы и расходы.
 * 4. Номер, для которого пользователь выбрал счёт, даёт перевод на этот счёт, а остаток счёта остаётся верным.
 * 5. Повторная загрузка не создаёт повторов и не отменяет правки пользователя.
 * 6. Номер второго счёта найден в описании операции.
 * 7. Операция с номером счёта проверяется при сохранении.
 */

using System.Net;
using System.Net.Http.Json;
using Janus.Api.Statements;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementTransfersTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string OPERATIONS_URI = "/api/operations?from=2026-12-01&to=2026-12-31";
    private const string FLOW_URI = "/api/reports/flow?from=2026-12-01&to=2026-12-31";
    private const string EXTERNAL_NUMBER = "30601810000000004321";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _out = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Между своими счетами",
        Amount = "500",
    };

    private static readonly StatementRow _in = _out with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    private static readonly StatementRow _numbered = _out with
    {
        Description = $"Перечисление средств со счета {StatementFile.ACCOUNT} на счет {EXTERNAL_NUMBER}",
    };

    /*
     * Этот тест проверяет, что кредитный счёт узнан по названию карты.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Кредитная карта", AccountKinds.CREDIT)]
    [InlineData("Карта", null)]
    public async Task Preview_RecognizesCreditAccount(string cardName, string? expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(new StatementRow() { CardName = cardName }) };

        // Act
        StatementPreview preview = await PostAsync<StatementPreview>(api, $"{URI}/preview", request, cancellationToken);

        // Assert
        Assert.Equal(expected, preview.Accounts.Single().Kind);
    }

    /*
     * Этот тест проверяет, что счёт, от которого известен только номер, показан до загрузки вместе с суммами.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_ListsCounterparty()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(_numbered, _numbered, _out) };

        // Act
        StatementPreview preview = await PostAsync<StatementPreview>(api, $"{URI}/preview", request, cancellationToken);

        // Assert
        Assert.Equal([new StatementAccount(EXTERNAL_NUMBER, string.Empty, 2, 1000m, 0m, null, AccountKinds.BROKERAGE)], preview.Counterparties);
    }

    /*
     * Этот тест проверяет, что условия кредита из загрузки сохранены, а долг совпадает с указанным.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_SavesCreditTerms()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        DateOnly graceEndsOn = new(2027, 2, 1);
        ImportAccountRequest account = CreateAccount(StatementFile.ACCOUNT, balance: -100m) with
        {
            Settings = new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 50000m, GraceEndsOn = graceEndsOn, Today = _today },
        };

        // Act
        await ImportAsync(api, [account], cancellationToken, new StatementRow());

        // Assert
        CreditAccountDetails credit = (await GetAccountsAsync(api, cancellationToken)).OfType<CreditAccountDetails>().Single();
        Assert.Equal((50000m, -100m, graceEndsOn), (credit.Limit, credit.Balance, credit.GraceEndsOn));
    }

    /*
     * Этот тест проверяет, что неверные условия кредита отклоняют загрузку.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_ReturnsBadRequest_WhenLimitIsInvalid()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(new StatementRow()),
            Today = _today,
            Accounts = [CreateAccount(StatementFile.ACCOUNT) with { Settings = new SaveCreditAccountRequest() { Name = "Кредитка" } }],
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что расход и доход двух счетов одной выписки стали одним переводом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksTransfer_WithinStatement()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT), CreateAccount(StatementFile.OTHER_ACCOUNT)], cancellationToken, _in, _out);

        // Assert
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        Assert.Equal(
            (OperationKind.Transfer, await FindAccountIdAsync(api, "1234", cancellationToken), await FindAccountIdAsync(api, "5678", cancellationToken)),
            (operation.Kind, operation.AccountId, operation.TargetAccountId!.Value));
    }

    /*
     * Этот тест проверяет, что вторая сторона перевода найдена, когда выписки двух счетов загружены по очереди.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_LinksTransfer_BetweenStatements(bool isIncomeFirst)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow first = isIncomeFirst ? _in : _out;
        StatementRow second = isIncomeFirst ? _out : _in;
        await ImportAsync(api, [CreateAccount(first.Account!)], cancellationToken, first);

        // Act
        await ImportAsync(api, [CreateAccount(second.Account!)], cancellationToken, second);

        // Assert
        Assert.Equal([OperationKind.Transfer], (await GetOperationsAsync(api, cancellationToken)).Select(operation => operation.Kind));
    }

    /*
     * Этот тест проверяет, что перевод из двух выписок при повторной загрузке любой из них не повторяется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(StatementFile.ACCOUNT)]
    [InlineData(StatementFile.OTHER_ACCOUNT)]
    public async Task Import_KeepsLinkedTransfer_WhenRepeated(string number)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT), CreateAccount(StatementFile.OTHER_ACCOUNT)], cancellationToken, _in, _out);
        Guid accountId = await FindAccountIdAsync(api, number[^4..], cancellationToken);

        // Act
        ImportResult result = await ImportAsync(
            api, [CreateAccount(number, accountId)], cancellationToken, number == StatementFile.ACCOUNT ? _out : _in);

        // Assert
        Assert.Equal(new ImportResult(0, 1, 0), result);
    }

    /*
     * Этот тест проверяет, что одинаковой суммы мало: обычный доход на другом счёте переводом не становится.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_DoesNotLinkOrdinaryIncome()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportAccountRequest[] accounts = [CreateAccount(StatementFile.ACCOUNT), CreateAccount(StatementFile.OTHER_ACCOUNT)];

        // Act
        ImportResult result = await ImportAsync(api, accounts, cancellationToken, _out, _in with { Description = "Зарплата" });

        // Assert
        Assert.Equal(new ImportResult(2, 0, 0), result);
    }

    /*
     * Этот тест проверяет, что перевод, введённый вручную, узнан в выписке и не повторяется.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_AdoptsManualTransfer()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid cardId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid cashId = await api.CreateAccountAsync("Накопления", 0m, cancellationToken);
        SaveOperationRequest manual = new()
        {
            Kind = OperationKind.Transfer,
            Date = new DateOnly(2026, 12, 20),
            Amount = 500m,
            AccountId = cardId,
            TargetAccountId = cashId,
        };
        await api.CreateOperationAsync(manual, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT, cardId)], cancellationToken, _out);

        // Assert
        Assert.Equal(new ImportResult(0, 1, 0), result);
    }

    /*
     * Этот тест проверяет, что номер неизвестного счёта сохранён как цель или источник перевода.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Списание", OperationKind.Expense)]
    [InlineData("Пополнение", OperationKind.Income)]
    public async Task Import_KeepsUnknownNumber(string kind, OperationKind expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT)], cancellationToken, _numbered with { Kind = kind });

        // Assert
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        Assert.Equal((expected, EXTERNAL_NUMBER, null), (operation.Kind, operation.ExternalAccountNumber, operation.TargetAccountId));
    }

    /*
     * Этот тест проверяет, что перевод на неизвестный счёт показан отдельно от расходов.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Flow_SeparatesExternalTransfers()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT)], cancellationToken, _numbered, new StatementRow());

        // Act
        FlowReport flow = await api.GetAsync<FlowReport>(FLOW_URI, cancellationToken);

        // Assert
        Assert.Equal(
            (100m, new AccountKindFlow(AccountKinds.EXTERNAL, 0m, 500m)),
            (flow.Expenses.Sum(total => total.Amount), flow.AccountKinds.Single()));
    }

    /*
     * Этот тест проверяет, что в итогах счёта перевод на неизвестный счёт — перевод, а остаток на начало периода сходится.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task AccountReport_CountsExternalTransfers()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(
            api,
            [CreateAccount(StatementFile.ACCOUNT, balance: 1000m)],
            cancellationToken,
            _numbered,
            _numbered with { Kind = "Пополнение", Amount = "200" });
        Guid accountId = await FindAccountIdAsync(api, "1234", cancellationToken);

        // Act
        AccountReport report = await api.GetAsync<AccountReport>(
            $"/api/accounts/{accountId}/report?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal(
            (1300m, 200m, 500m, 1000m),
            (report.OpeningBalance, report.TransfersIn, report.TransfersOut, report.ClosingBalance));
    }

    /*
     * Этот тест проверяет, что номер, для которого выбран новый счёт, даёт перевод на него, а остаток равен указанному.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksNumber_ToChosenAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(
            api, [CreateAccount(StatementFile.ACCOUNT), CreateAccount(EXTERNAL_NUMBER, balance: 700m)], cancellationToken, _numbered);

        // Assert
        AccountDetails savings = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == "4321");
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        Assert.Equal((savings.Id, 700m), (operation.TargetAccountId!.Value, savings.Balance));
    }

    /*
     * Этот тест проверяет, что остаток существующего счёта не меняют переводы, сделанные до его создания.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsBalance_OfAccountCreatedLater()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid savingsId = await api.CreateAccountAsync("Копилка", 700m, cancellationToken);
        StatementRow old = _numbered with { Date = "20.12.2024" };

        // Act
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT), CreateAccount(EXTERNAL_NUMBER, savingsId)], cancellationToken, old);

        // Assert
        AccountDetails savings = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.Id == savingsId);
        Assert.Equal(700m, savings.Balance);
    }

    /*
     * Этот тест проверяет, что сохранённый номер связывается со счётом при следующей загрузке.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_LinksStoredNumber_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT)], cancellationToken, _numbered);
        Guid accountId = await FindAccountIdAsync(api, "1234", cancellationToken);

        // Act
        ImportResult result = await ImportAsync(
            api, [CreateAccount(StatementFile.ACCOUNT, accountId), CreateAccount(EXTERNAL_NUMBER, balance: 0m)], cancellationToken, _numbered);

        // Assert
        Assert.Equal(new ImportResult(0, 1, 0, 1), result);
    }

    /*
     * Этот тест проверяет, что расход, в который пользователь превратил перевод, при повторной загрузке остаётся расходом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsUserChoice_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT)], cancellationToken, _numbered);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        SaveOperationRequest change = CreateChange(operation) with { Category = "Подарки", ExternalAccountNumber = null };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, change);

        // Act
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT, operation.AccountId)], cancellationToken, _numbered);

        // Assert
        Assert.Equal(
            [operation with { Category = "Подарки", ExternalAccountNumber = null }],
            await GetOperationsAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет, что доход, который пользователь сам сделал переводом, узнан в выписке второго счёта.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_AdoptsTransfer_MadeFromIncome()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.OTHER_ACCOUNT)], cancellationToken, _in);
        OperationDetails income = (await GetOperationsAsync(api, cancellationToken)).Single();
        Guid cardId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        SaveOperationRequest change = CreateChange(income) with { Kind = OperationKind.Transfer, AccountId = cardId, TargetAccountId = income.AccountId };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{income.Id}", cancellationToken, change);

        // Act
        ImportResult result = await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT, cardId)], cancellationToken, _out);

        // Assert
        Assert.Equal(new ImportResult(0, 1, 0), result);
    }

    /*
     * Этот тест проверяет, какие операции с номером чужого счёта можно сохранить.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense, EXTERNAL_NUMBER, null, HttpStatusCode.OK)]
    [InlineData(OperationKind.Expense, "4321", null, HttpStatusCode.BadRequest)]
    [InlineData(OperationKind.Expense, "3060181000000000432x", null, HttpStatusCode.BadRequest)]
    [InlineData(OperationKind.Expense, EXTERNAL_NUMBER, "Подарки", HttpStatusCode.BadRequest)]
    public async Task Operation_ChecksExternalNumber(OperationKind kind, string number, string? category, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveOperationRequest request = new()
        {
            Kind = kind,
            Date = _today,
            Amount = 1m,
            AccountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken),
            Category = category,
            ExternalAccountNumber = number,
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/operations", cancellationToken, request);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что перевод на неизвестный счёт находится по номеру и не входит в сумму найденных расходов.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Search_FindsExternalNumber()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, [CreateAccount(StatementFile.ACCOUNT)], cancellationToken, _numbered);

        // Act
        OperationSearchResult result = await api.GetAsync<OperationSearchResult>("/api/operations/search?text=4321", cancellationToken);

        // Assert
        Assert.Equal((1, 0m), (result.Count, result.Expenses));
    }

    /*
     * Этот тест проверяет номер второго счёта в описании: свой номер и чужая последовательность цифр им не считаются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData($"Перечисление средств со счета {StatementFile.ACCOUNT} на счет {EXTERNAL_NUMBER}", EXTERNAL_NUMBER)]
    [InlineData($"Внесение наличных на счет {StatementFile.ACCOUNT}", null)]
    [InlineData("Между своими счетами", null)]
    [InlineData("Оплата по договору 123456789012345678901234", null)]
    public void Parse_FindsCounterparty(string description, string? expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(_out with { Description = description });

        // Act
        StatementOperation operation = AlfaBankStatement.Parse(file).Operations.Single();

        // Assert
        Assert.Equal(expected, operation.CounterpartyNumber);
    }

    private static ImportAccountRequest CreateAccount(string number, Guid? accountId = null, decimal? balance = null)
    {
        return new ImportAccountRequest()
        {
            Number = number,
            AccountId = accountId,
            Name = accountId is null ? $"Счёт {number[^4..]}" : null,
            Balance = balance,
        };
    }

    private static SaveOperationRequest CreateChange(OperationDetails operation)
    {
        return new SaveOperationRequest()
        {
            Kind = operation.Kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = operation.AccountId,
            Title = operation.Title,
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
        return api.GetAsync<OperationDetails[]>(OPERATIONS_URI, cancellationToken);
    }

    private static Task<AccountDetails[]> GetAccountsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
    }

    private static async Task<Guid> FindAccountIdAsync(ApiFixture api, string digits, CancellationToken cancellationToken)
    {
        return (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == digits).Id;
    }
}
