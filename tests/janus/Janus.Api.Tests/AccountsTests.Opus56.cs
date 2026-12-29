/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется раздел «Счета» API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Отчёт, остатки по дням и операции одного счёта учитывают обе стороны перевода.
 * 2. Чужой счёт не виден, его нельзя закрыть или открыть.
 * 3. Закрывается только счёт без денег и плановых платежей. Закрытый открывается вручную или при загрузке выписки.
 * 4. Доходы и расходы счёта складываются по MCC и по названиям.
 * 5. Банк и цифры номера сохраняются, если заданы верно.
 * 6. Номера договоров заменяют прежние, а без них в запросе прежние остаются. Договор другого счёта указать нельзя.
 */

using System.Globalization;
using System.Net;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class AccountsTests
{
    private static readonly DateOnly _today = new(2026, 12, 20);

    /*
     * Этот тест проверяет итоги счёта: остатки в начале и в конце, доходы, расходы, переводы и день первой операции.
     * Операция до периода входит только в начальный остаток.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Карта", "2026-12-01", "900|1100|Зарплата=500|Продукты=50,=50|0|200|2026-11-30")]
    [InlineData("Карта", "0001-01-01", "1000|1100|Зарплата=500|Продукты=150,=50|0|200|2026-11-30")]
    [InlineData("Наличные", "2026-12-01", "0|200|||200|0|2026-12-20")]
    public async Task GetReport_ReturnsAccountTotals(string name, string from, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Dictionary<string, Guid> accounts = await FillAsync(api, cancellationToken);

        // Act
        AccountReport report = await api.GetAsync<AccountReport>($"/api/accounts/{accounts[name]}/report?from={from}&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal(
            expected,
            string.Join(
                '|',
                Format(report.OpeningBalance),
                Format(report.ClosingBalance),
                Format(report.Income),
                Format(report.Expenses),
                Format(report.TransfersIn),
                Format(report.TransfersOut),
                report.FirstOperationOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
    }

    /*
     * Этот тест проверяет, что расходы и доходы счёта складываются по MCC и по названиям.
     * Операции другого счёта, вне периода и переводы в суммы не входят.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetReport_ReturnsTotals_ByMccAndTitle()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid card = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid cash = await api.CreateAccountAsync("Наличные", 0m, cancellationToken);
        SaveOperationRequest[] operations =
        [
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 10m, AccountId = card, Mcc = "5411", Title = "Рынок", Category = "Еда" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 20m, AccountId = card, Mcc = "5411", Title = "Лавка" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 5m, AccountId = card, Mcc = "5812", Title = "Рынок" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 1m, AccountId = card },
            new() { Kind = OperationKind.Income, Date = _today, Amount = 100m, AccountId = card, Title = "Аванс" },
            new() { Kind = OperationKind.Transfer, Date = _today, Amount = 7m, AccountId = card, TargetAccountId = cash, Title = "Рынок" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 40m, AccountId = cash, Mcc = "5411", Title = "Рынок" },
            new() { Kind = OperationKind.Expense, Date = _today.AddDays(1), Amount = 80m, AccountId = card, Mcc = "5411", Title = "Рынок" },
        ];
        foreach (SaveOperationRequest operation in operations)
        {
            await api.CreateOperationAsync(operation, cancellationToken);
        }

        // Act
        AccountReport report = await api.GetAsync<AccountReport>($"/api/accounts/{card}/report?from=2026-12-20&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal(
            "5411=30,5812=5,=1|=100|Лавка=20,Рынок=15,=1|Аванс=100",
            string.Join(
                '|',
                string.Join(',', report.ExpensesByMcc.Select(total => $"{total.Mcc}={Format(total.Amount)}")),
                string.Join(',', report.IncomeByMcc.Select(total => $"{total.Mcc}={Format(total.Amount)}")),
                string.Join(',', report.ExpensesByTitle.Select(total => $"{total.Title}={Format(total.Amount)}")),
                string.Join(',', report.IncomeByTitle.Select(total => $"{total.Title}={Format(total.Amount)}"))));
    }

    /*
     * Этот тест проверяет остаток одного счёта по дням: перевод меняет оба счёта, плановый платёж — только свой.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Карта", "900,1100,1070")]
    [InlineData("Наличные", "0,200,200")]
    public async Task GetBalance_ReturnsAccountBalance_WithTransfers(string name, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Dictionary<string, Guid> accounts = await FillAsync(api, cancellationToken);

        // Act
        DailyBalance[] balances = await api.GetAsync<DailyBalance[]>(
            $"/api/reports/balance?from=2026-12-19&to=2026-12-21&accountId={accounts[name]}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(',', balances.Select(balance => Format(balance.Balance))));
    }

    /*
     * Этот тест проверяет, что список операций счёта содержит и входящие переводы.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Карта", 6)]
    [InlineData("Наличные", 1)]
    public async Task GetOperations_ReturnsAccountOperations(string name, int expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Dictionary<string, Guid> accounts = await FillAsync(api, cancellationToken);

        // Act
        OperationDetails[] operations = await api.GetAsync<OperationDetails[]>(
            $"/api/operations?from=2026-11-01&to=2026-12-31&accountId={accounts[name]}", cancellationToken);

        // Assert
        Assert.Equal(expected, operations.Length);
    }

    /*
     * Этот тест проверяет, что чужой счёт для пользователя не существует, а неверный период отклоняется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("GET", "report?from=2026-12-01&to=2026-12-20", true, HttpStatusCode.NotFound)]
    [InlineData("PUT", "closed?on=2026-12-20", true, HttpStatusCode.NotFound)]
    [InlineData("DELETE", "closed", true, HttpStatusCode.NotFound)]
    [InlineData("GET", "report?from=2026-12-02&to=2026-12-01", false, HttpStatusCode.BadRequest)]
    [InlineData("PUT", "closed", false, HttpStatusCode.BadRequest)]
    public async Task Account_ReturnsRefusal(string method, string path, bool isForeign, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", 0m, cancellationToken, isForeign ? Guid.NewGuid() : null);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(new HttpMethod(method), $"/api/accounts/{id}/{path}", cancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что остаток чужого счёта равен нулю, как у несуществующего.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetBalance_ReturnsZero_ForOtherUser()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Чужая карта", 1000m, cancellationToken, Guid.NewGuid());

        // Act
        DailyBalance[] balances = await api.GetAsync<DailyBalance[]>(
            $"/api/reports/balance?from=2026-12-20&to=2026-12-20&accountId={id}", cancellationToken);

        // Assert
        Assert.Equal([new DailyBalance(_today, 0m)], balances);
    }

    /*
     * Этот тест проверяет, что закрывается только счёт с нулевым остатком и без плановых платежей.
     * Операции заданы суммами: плюс — доход, минус — расход, второе число — через сколько дней операция.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(0, "", HttpStatusCode.NoContent)]
    [InlineData(100, "-100:0", HttpStatusCode.NoContent)]
    [InlineData(100, "", HttpStatusCode.Conflict)]
    [InlineData(0, "-100:0", HttpStatusCode.Conflict)]
    [InlineData(100, "-100:1", HttpStatusCode.Conflict)]
    [InlineData(0, "100:1 -100:2", HttpStatusCode.Conflict)]
    public async Task Close_ReturnsStatus_DependingOnMoney(int openingBalance, string operations, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", openingBalance, cancellationToken);
        foreach (int[] operation in operations.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(text => text.Split(':').Select(int.Parse).ToArray()))
        {
            SaveOperationRequest request = new()
            {
                Kind = operation[0] > 0 ? OperationKind.Income : OperationKind.Expense,
                Amount = Math.Abs(operation[0]),
                Date = _today.AddDays(operation[1]),
                AccountId = id,
            };
            await api.CreateOperationAsync(request, cancellationToken);
        }

        // Act
        using HttpResponseMessage response = await CloseAsync(api, id, cancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что закрытый счёт остаётся в списке с пометкой, а открытый снова её теряет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task GetAccounts_ReturnsClosedMark(bool isReopened, bool expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        using HttpResponseMessage closing = await CloseAsync(api, id, cancellationToken);
        if (isReopened)
        {
            using HttpResponseMessage reopening = await api.SendAsUserAsync(HttpMethod.Delete, $"/api/accounts/{id}/closed", cancellationToken);
        }

        // Act
        AccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(expected, account.IsClosed);
    }

    /*
     * Этот тест проверяет, что загрузка выписки на закрытый счёт открывает его снова.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task ImportStatement_ReopensAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        using HttpResponseMessage closing = await CloseAsync(api, id, cancellationToken);
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(new StatementRow()),
            Today = _today,
            Accounts = [new ImportAccountRequest() { Number = StatementFile.ACCOUNT, AccountId = id }],
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/statements/alfa-bank", cancellationToken, request);

        // Assert
        Assert.False((await GetAccountAsync(api, cancellationToken)).IsClosed);
    }

    /*
     * Этот тест проверяет, что сохраняются только верные цифры номера и только вместе с банком.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(Bank.AlfaBank, "1234", HttpStatusCode.NoContent, "AlfaBank 1234")]
    [InlineData(Bank.AlfaBank, "", HttpStatusCode.NoContent, "AlfaBank ")]
    [InlineData(null, null, HttpStatusCode.NoContent, " ")]
    [InlineData(null, "1234", HttpStatusCode.BadRequest, " ")]
    [InlineData(Bank.AlfaBank, "12a4", HttpStatusCode.BadRequest, " ")]
    [InlineData(Bank.AlfaBank, "12345", HttpStatusCode.BadRequest, " ")]
    public async Task Update_SavesBank_IfValid(Bank? bank, string? digits, HttpStatusCode expectedStatus, string expectedBank)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        SaveAccountRequest request = new() { Name = "Карта", Bank = bank, BankAccountDigits = digits };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, request);

        // Assert
        AccountDetails account = await GetAccountAsync(api, cancellationToken);
        Assert.Equal((expectedStatus, expectedBank), (response.StatusCode, $"{account.Bank} {account.BankAccountDigits}"));
    }

    /*
     * Этот тест проверяет, какие договоры остались у счёта, у которого уже был договор 1234567.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(null, HttpStatusCode.NoContent, "1234567")]
    [InlineData("", HttpStatusCode.NoContent, "")]
    [InlineData("AB-0001 1234567 AB-0001", HttpStatusCode.NoContent, "1234567 AB-0001")]
    [InlineData("1234", HttpStatusCode.BadRequest, "1234567")]
    [InlineData("аренда", HttpStatusCode.BadRequest, "1234567")]
    [InlineData("7654321", HttpStatusCode.BadRequest, "1234567")]
    public async Task Update_SavesContracts_IfValid(string? numbers, HttpStatusCode expectedStatus, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveAccountRequest account = new() { Name = "Копилка", ContractNumbers = ["1234567"] };
        using HttpResponseMessage created = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, account);
        Guid id = (await GetAccountAsync(api, cancellationToken)).Id;
        using HttpResponseMessage other = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, new SaveAccountRequest() { Name = "Другой", ContractNumbers = ["7654321"] });
        SaveAccountRequest request = account with { ContractNumbers = numbers?.Split(' ', StringSplitOptions.RemoveEmptyEntries) };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, request);

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-20", cancellationToken);
        Assert.Equal((expectedStatus, expected), (response.StatusCode, string.Join(' ', accounts.Single(details => details.Id == id).ContractNumbers ?? [])));
    }

    /*
     * Этот тест проверяет, что новый счёт с чужим договором не создан, а у другого пользователя тот же договор возможен.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false, HttpStatusCode.BadRequest)]
    [InlineData(true, HttpStatusCode.OK)]
    public async Task Create_RefusesTakenContract(bool isOtherUser, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveAccountRequest request = new() { Name = "Копилка", ContractNumbers = ["1234567"] };
        using HttpResponseMessage created = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, request);

        // Act
        using HttpResponseMessage response = await api.SendAsync(HttpMethod.Post, "/api/accounts", api.CreateToken((isOtherUser ? Guid.NewGuid() : api.UserId).ToString()), cancellationToken, request);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<Dictionary<string, Guid>> FillAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        Guid card = await api.CreateAccountAsync("Карта", 1000m, cancellationToken);
        Guid cash = await api.CreateAccountAsync("Наличные", 0m, cancellationToken);

        SaveOperationRequest[] operations =
        [
            new() { Kind = OperationKind.Expense, Date = new DateOnly(2026, 11, 30), Amount = 100m, AccountId = card, Category = "Продукты" },
            new() { Kind = OperationKind.Income, Date = _today, Amount = 500m, AccountId = card, Category = "Зарплата" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 50m, AccountId = card, Category = "Продукты" },
            new() { Kind = OperationKind.Expense, Date = _today, Amount = 50m, AccountId = card },
            new() { Kind = OperationKind.Transfer, Date = _today, Amount = 200m, AccountId = card, TargetAccountId = cash },
            new() { Kind = OperationKind.Expense, Date = _today.AddDays(1), Amount = 30m, AccountId = card, Category = "Связь" },
        ];

        foreach (SaveOperationRequest operation in operations)
        {
            await api.CreateOperationAsync(operation, cancellationToken);
        }

        return new Dictionary<string, Guid>() { ["Карта"] = card, ["Наличные"] = cash };
    }

    private static Task<HttpResponseMessage> CloseAsync(ApiFixture api, Guid id, CancellationToken cancellationToken)
    {
        return api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}/closed?on=2026-12-20", cancellationToken);
    }

    private static async Task<AccountDetails> GetAccountAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-20", cancellationToken)).Single();
    }

    // При равных суммах порядок категорий не задан, поэтому категория без названия выводится последней.
    private static string Format(IReadOnlyList<CategoryTotal> totals)
    {
        return string.Join(
            ',',
            totals
                .OrderByDescending(total => total.Amount)
                .ThenBy(total => total.Category is null)
                .Select(total => $"{total.Category}={Format(total.Amount)}"));
    }

    private static string Format(decimal amount)
    {
        return amount.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
