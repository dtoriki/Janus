/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются кредитные счета API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Последний день без процентов: отсчёт со дня первого использования, погашение, новый долг, долг до первой операции.
 * 2. День, указанный вручную, действует только для того долга, при котором он указан.
 * 3. Кредитный счёт не входит в общий остаток, а перевод на него уменьшает свои деньги.
 * 4. Кредитные деньги в «Потоке» показаны отдельно от доходов и расходов.
 * 5. Неверные условия отклоняются, верные сохраняются и снимаются.
 * 6. Вид счёта меняется в обе стороны, операции остаются прежними.
 * 7. Счёт с долгом закрыть нельзя, а вместе со счётом удаляются и его условия.
 */

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class CreditAccountsTests
{
    private static readonly DateOnly _today = new(2026, 12, 20);

    /*
     * Этот тест проверяет день появления долга и последний день без процентов. Операции заданы датой и суммой:
     * минус — покупка, плюс — погашение. Покупка, погашенная в тот же день, долга не создаёт, плановая не учитывается.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(60, 0, "09-02:-100", "2026-09-02 2026-11-01")]
    [InlineData(60, 0, "11-16:-100 12-03:-50", "2026-11-16 2027-01-15")]
    [InlineData(60, 0, "11-16:-100 12-01:60 12-03:-50", "2026-11-16 2027-01-15")]
    [InlineData(60, 0, "11-16:-100 12-01:100 12-03:-50", "2026-12-03 2027-02-01")]
    [InlineData(60, 0, "11-16:-100 11-16:100", " ")]
    [InlineData(60, 0, "12-25:-100", " ")]
    [InlineData(60, 30, "11-16:-20 12-03:-50", "2026-12-03 2027-02-01")]
    [InlineData(60, -30, "11-16:-20", " ")]
    [InlineData(60, -30, "11-16:30 12-03:-50", "2026-12-03 2027-02-01")]
    [InlineData(null, 0, "11-16:-100", "2026-11-16 ")]
    public async Task GetAccounts_ReturnsGraceEnd(int? days, int openingBalance, string operations, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m, GraceDays = days }, openingBalance, cancellationToken);
        await AddOperationsAsync(api, id, operations, cancellationToken);

        // Act
        CreditAccountDetails credit = await GetCreditAsync(api, "2026-12-20", cancellationToken);

        // Assert
        Assert.Equal(expected, $"{Format(credit.DebtSince)} {Format(credit.GraceEndsOn)}");
    }

    /*
     * Этот тест проверяет, что день, указанный 20 декабря, заменяет вычисленный, пока долг не погашен.
     * Следующему долгу он не подходит.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(0, "11-16:-100", "2026-12-20", "2027-01-12 True")]
    [InlineData(-100, "", "2026-12-20", "2027-01-12 True")]
    [InlineData(0, "11-16:-100 12-22:50", "2026-12-25", "2027-01-12 True")]
    [InlineData(0, "11-16:-100 12-22:100", "2026-12-23", " False")]
    [InlineData(0, "11-16:-100 12-22:100 12-24:-10", "2026-12-25", "2027-02-22 False")]
    public async Task GetAccounts_ReturnsManualGraceEnd_UntilRepaid(int openingBalance, string operations, string on, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveCreditAccountRequest request = new() { Limit = 1000m, GraceDays = 60, GraceEndsOn = new DateOnly(2027, 1, 12), Today = _today };
        Guid id = await CreateAsync(api, request, openingBalance, cancellationToken);
        await AddOperationsAsync(api, id, operations, cancellationToken);

        // Act
        CreditAccountDetails credit = await GetCreditAsync(api, on, cancellationToken);

        // Assert
        Assert.Equal(expected, $"{Format(credit.GraceEndsOn)} {credit.IsGraceEndManual}");
    }

    /*
     * Этот тест проверяет общий остаток по дням: покупка с кредитного счёта его не меняет, погашение уменьшает,
     * перевод с кредитного счёта увеличивает, а перевод между обычными счетами не меняет.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetBalance_CountsOwnMoneyOnly()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        DailyBalance[] balances = await api.GetAsync<DailyBalance[]>("/api/reports/balance?from=2026-12-15&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal([1000m, 1000m, 970m, 975m, 975m, 965m], balances.Select(balance => balance.Balance));
    }

    /*
     * Этот тест проверяет «Поток»: покупка с кредитного счёта входит в расходы, а остаток — только свои деньги.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_ReturnsCreditExpenses_AndOwnBalance()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal((110m, 965m), (report.Expenses.Sum(total => total.Amount), report.ClosingBalance));
    }

    /*
     * Этот тест проверяет кредитные деньги в «Потоке»: пришли покупка и перевод с кредитного счёта, ушло погашение.
     * До 15 декабря операций по кредиту нет, поэтому нет и строки.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("2026-12-01", "2026-12-20", "credit 105 30")]
    [InlineData("2026-12-17", "2026-12-17", "credit 0 30")]
    [InlineData("2026-12-01", "2026-12-15", "")]
    public async Task GetFlow_ReturnsCreditMoney_Separately(string from, string to, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>($"/api/reports/flow?from={from}&to={to}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(',', report.AccountKinds.Select(flow =>
            string.Create(CultureInfo.InvariantCulture, $"{flow.Kind} {flow.In:0} {flow.Out:0}"))));
    }

    /*
     * Этот тест проверяет, что изменение своих денег складывается из доходов, расходов и кредитных денег.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_SumsUpToBalanceChange()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-20", cancellationToken);

        // Assert
        decimal change = report.Income.Sum(total => total.Amount) - report.Expenses.Sum(total => total.Amount) + report.AccountKinds.Sum(flow => flow.In - flow.Out);
        Assert.Equal(report.ClosingBalance - 1000m, change);
    }

    /*
     * Этот тест проверяет, что перевод между кредитными счетами кредитными деньгами не считается.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_SkipsTransfersBetweenCredits()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid first = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m }, 0m, cancellationToken);
        Guid second = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m }, -100m, cancellationToken);
        SaveOperationRequest transfer = new() { Kind = OperationKind.Transfer, Date = _today, Amount = 100m, AccountId = first, TargetAccountId = second };
        await api.CreateOperationAsync(transfer, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Empty(report.AccountKinds);
    }

    /*
     * Этот тест проверяет, какие условия принимаются.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("""{"limit":1000}""", HttpStatusCode.OK)]
    [InlineData("""{"limit":1000,"graceDays":730}""", HttpStatusCode.OK)]
    [InlineData("""{"limit":1000,"graceEndsOn":"2027-01-12","today":"2026-12-20"}""", HttpStatusCode.OK)]
    [InlineData("""{"limit":0}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"limit":-5}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"limit":10.001}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"limit":1000,"graceDays":0}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"limit":1000,"graceDays":731}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"limit":1000,"graceEndsOn":"2027-01-12"}""", HttpStatusCode.BadRequest)]
    public async Task Create_ReturnsStatus_DependingOnCredit(string credit, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        JsonObject request = new() { ["kind"] = AccountKinds.CREDIT, ["name"] = "Кредитка" };
        foreach ((string name, JsonNode? value) in JsonNode.Parse(credit)!.AsObject())
        {
            request[name] = value?.DeepClone();
        }

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, request);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что счёт с операцией меняет вид в обе стороны, а его остаток остаётся прежним.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(true, "CreditAccountDetails -50")]
    [InlineData(false, "AccountDetails -50")]
    public async Task Update_ChangesKind(bool isCredit, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveCreditAccountRequest credit = new() { Name = "Карта", Limit = 1000m, GraceDays = 60 };
        SaveAccountRequest ordinary = new() { Name = "Карта" };
        Guid id = isCredit
            ? await api.CreateAccountAsync("Карта", 0m, cancellationToken)
            : await CreateAsync(api, credit, 0m, cancellationToken);
        await AddOperationsAsync(api, id, "12-10:-50", cancellationToken);

        // Act
        await SaveAsync(api, id, isCredit ? credit : ordinary, cancellationToken);

        // Assert
        AccountDetails account = (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-20", cancellationToken)).Single();
        Assert.Equal(expected, string.Create(CultureInfo.InvariantCulture, $"{account.GetType().Name} {account.Balance:0}"));
    }

    /*
     * Этот тест проверяет, что повторное сохранение меняет условия, а не добавляет вторые.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ReplacesTerms()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m, GraceDays = 60 }, 0m, cancellationToken);

        // Act
        await SaveAsync(api, id, new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 2000m }, cancellationToken);

        // Assert
        CreditAccountDetails credit = await GetCreditAsync(api, "2026-12-20", cancellationToken);
        Assert.Equal((2000m, null), (credit.Limit, credit.GraceDays));
    }

    /*
     * Этот тест проверяет, что вместе со счётом удаляются его условия.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Delete_RemovesTerms()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m }, 0m, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Delete, $"/api/accounts/{id}", cancellationToken);

        // Assert
        Assert.False(await api.ExecuteAsync(provider =>
            provider.GetRequiredService<JanusBudgetContext>().CreditAccounts.AnyAsync(cancellationToken)));
    }

    /*
     * Этот тест проверяет, что закрывается только погашенный счёт, а причина отказа говорит о долге.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(0, HttpStatusCode.NoContent, false)]
    [InlineData(-100, HttpStatusCode.Conflict, true)]
    [InlineData(100, HttpStatusCode.Conflict, false)]
    public async Task Close_ReturnsStatus_DependingOnDebt(int openingBalance, HttpStatusCode expectedStatus, bool isDebtNamed)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m }, openingBalance, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}/closed?on=2026-12-20", cancellationToken);

        // Assert
        string body = System.Text.RegularExpressions.Regex.Unescape(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal((expectedStatus, isDebtNamed), (response.StatusCode, body.Contains("есть долг", StringComparison.Ordinal)));
    }

    // Две обычные карты с остатком 1000 и кредитная с долгом. Свои деньги меняют только 17, 18 и 20 декабря.
    private static async Task FillAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        Guid card = await api.CreateAccountAsync("Карта", 700m, cancellationToken);
        Guid cash = await api.CreateAccountAsync("Наличные", 300m, cancellationToken);
        Guid credit = await CreateAsync(api, new SaveCreditAccountRequest() { Limit = 1000m, GraceDays = 60 }, -500m, cancellationToken);
        SaveOperationRequest[] operations =
        [
            new() { Kind = OperationKind.Expense, Date = new DateOnly(2026, 12, 16), Amount = 100m, AccountId = credit },
            new() { Kind = OperationKind.Transfer, Date = new DateOnly(2026, 12, 17), Amount = 30m, AccountId = card, TargetAccountId = credit },
            new() { Kind = OperationKind.Transfer, Date = new DateOnly(2026, 12, 18), Amount = 5m, AccountId = credit, TargetAccountId = card },
            new() { Kind = OperationKind.Transfer, Date = new DateOnly(2026, 12, 19), Amount = 50m, AccountId = card, TargetAccountId = cash },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 10m, AccountId = cash },
        ];

        foreach (SaveOperationRequest operation in operations)
        {
            await api.CreateOperationAsync(operation, cancellationToken);
        }
    }

    private static async Task<Guid> CreateAsync(ApiFixture api, SaveCreditAccountRequest credit, decimal openingBalance, CancellationToken cancellationToken)
    {
        SaveAccountRequest request = credit with { Name = "Кредитка", OpeningBalance = openingBalance };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, Serialize(request));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<Guid>(cancellationToken);
    }

    private static async Task SaveAsync(ApiFixture api, Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, Serialize(request));
        response.EnsureSuccessStatusCode();
    }

    // Вид счёта записывается, только если тип запроса при сериализации — общий.
    private static JsonElement Serialize(SaveAccountRequest request)
    {
        return JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web);
    }

    private static async Task AddOperationsAsync(ApiFixture api, Guid accountId, string operations, CancellationToken cancellationToken)
    {
        foreach (string[] operation in operations.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(text => text.Split(':')))
        {
            decimal amount = decimal.Parse(operation[1], CultureInfo.InvariantCulture);
            SaveOperationRequest request = new()
            {
                Kind = amount > 0 ? OperationKind.Income : OperationKind.Expense,
                Amount = Math.Abs(amount),
                Date = DateOnly.Parse($"2026-{operation[0]}", CultureInfo.InvariantCulture),
                AccountId = accountId,
            };
            await api.CreateOperationAsync(request, cancellationToken);
        }
    }

    private static async Task<CreditAccountDetails> GetCreditAsync(ApiFixture api, string on, CancellationToken cancellationToken)
    {
        return (CreditAccountDetails)(await api.GetAsync<AccountDetails[]>($"/api/accounts?on={on}", cancellationToken)).Single();
    }

    private static string? Format(DateOnly? date)
    {
        return date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
