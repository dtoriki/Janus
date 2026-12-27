/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется загрузка выписки Альфа-Банка через API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Содержание выписки показано до загрузки, а знакомый счёт найден.
 * 2. Операции попадают на новый или выбранный счёт, остаток совпадает с указанным.
 * 3. Повторная загрузка не создаёт повторов и не отменяет правки пользователя.
 * 4. Операция в обработке заменяется проведённой, а отменённая удаляется.
 * 5. Категория берётся своя или из выписки.
 * 6. Неверный выбор и чужой счёт отклоняются.
 * 7. Порядок операций внутри дня сохраняется.
 */

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementImportTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string OPERATIONS_URI = "/api/operations?from=2026-12-01&to=2026-12-31";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _expense = new();
    private static readonly StatementRow _income = new() { Kind = "Пополнение", Amount = "1000", Description = "Зарплата", Card = null, Mcc = null, Category = "Пополнения" };
    private static readonly StatementRow _pending = new() { Status = "В обработке", Description = "GOROD/KAFE", Amount = "300", Mcc = "5812", Category = "Прочие расходы" };

    /*
     * Этот тест проверяет период, счета и итоги выписки, которую ещё не загружали.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_ReturnsTotals()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new()
        {
            File = StatementFile.Create(_expense, _income with { Date = "25.12.2026" }, _expense with { Currency = "USD" }),
        };

        // Act
        JsonElement preview = await PostAsync<JsonElement>(api, $"{URI}/preview", request, cancellationToken);

        // Assert
        JsonElement expected = JsonSerializer.SerializeToElement(
            new StatementPreview(
                Bank.AlfaBank,
                new DateOnly(2026, 12, 20),
                new DateOnly(2026, 12, 25),
                1,
                [new StatementAccount(StatementFile.ACCOUNT, StatementFile.ACCOUNT_NAME, 2, 1000m, 100m, null)]),
            JsonSerializerOptions.Web);
        Assert.True(JsonElement.DeepEquals(expected, preview), preview.GetRawText());
    }

    /*
     * Этот тест проверяет, что в следующей выписке счёт узнан по прошлой загрузке.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_FindsAccount_AfterImport()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _expense), cancellationToken);
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);

        // Act
        StatementPreview preview = await PostAsync<StatementPreview>(
            api, $"{URI}/preview", new PreviewStatementRequest() { File = StatementFile.Create(_income) }, cancellationToken);

        // Assert
        Assert.Equal(accountId, preview.Accounts.Single().AccountId);
    }

    /*
     * Этот тест проверяет, что операция загружена на новый счёт со всеми данными.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_CreatesOperation()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, CreateRequest(null, _expense), cancellationToken);

        // Assert
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);
        Assert.Equal(
            new OperationDetails(
                operation.Id, OperationKind.Expense, new DateOnly(2026, 12, 20), 100m, accountId, null, null, "5411", "MAGAZIN"),
            operation);
    }

    /*
     * Этот тест проверяет, что операции одного дня идут в том же порядке, что и в выписке: новые сверху.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsOrder_WithinDay()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        string[] titles = Enumerable.Range(1, 20).Select(number => $"МАГАЗИН {number}").ToArray();
        StatementRow[] rows = titles.Select(title => _expense with { Description = title }).ToArray();

        // Act
        await ImportAsync(api, CreateRequest(null, rows), cancellationToken);

        // Assert
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        Assert.Equal(titles, operations.Select(operation => operation.Title));
    }

    /*
     * Этот тест проверяет, что сегодняшний остаток нового и прежнего счёта совпадает с указанным.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_MatchesBalance(bool isExisting)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid? accountId = isExisting ? await api.CreateAccountAsync("Карта", 77m, cancellationToken) : null;
        ImportStatementRequest request = CreateRequest(accountId, 5000.5m, _expense, _income);

        // Act
        await ImportAsync(api, request, cancellationToken);

        // Assert
        AccountDetails account = (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken)).Single();
        Assert.Equal((4100.5m, 5000.5m, Bank.AlfaBank), (account.OpeningBalance, account.Balance, account.Bank));
    }

    /*
     * Этот тест проверяет, что без указанного остатка начальный остаток счёта не меняется.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsOpeningBalance_WhenBalanceIsNotGiven()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 77m, cancellationToken);

        // Act
        await ImportAsync(api, CreateRequest(accountId, _expense), cancellationToken);

        // Assert
        AccountDetails account = (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken)).Single();
        Assert.Equal(77m, account.OpeningBalance);
    }

    /*
     * Этот тест проверяет, что пересекающаяся выписка добавляет только новые операции, в том числе одинаковые.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_AddsOnlyNewOperations_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _expense, _expense, _income), cancellationToken);
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, CreateRequest(accountId, _expense, _expense, _expense, _income), cancellationToken);

        // Assert
        Assert.Equal(new ImportResult(1, 3, 0), result);
    }

    /*
     * Этот тест проверяет, что повторная загрузка не отменяет правки пользователя.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsUserChanges_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _expense), cancellationToken);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        SaveOperationRequest change = new()
        {
            Kind = OperationKind.Expense,
            Date = operation.Date.AddDays(-1),
            Amount = 90m,
            AccountId = operation.AccountId,
            Category = "Своя",
            Title = "Ужин",
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, change);

        // Act
        await ImportAsync(api, CreateRequest(operation.AccountId, _expense) with { UseBankCategories = true }, cancellationToken);

        // Assert
        Assert.Equal(
            [operation with { Date = change.Date, Amount = 90m, Category = "Своя", Mcc = null, Title = "Ужин" }],
            await GetOperationsAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет, что проведённая операция заменяет ту же операцию в обработке, даже если изменилось описание.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("300", 0, 1, 0)]
    [InlineData("310", 1, 0, 1)]
    public async Task Import_ReplacesPendingOperation(string amount, int added, int known, int removed)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _pending), cancellationToken);
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);
        StatementRow completed = _pending with { Status = "Выполнен", Description = @"OTHER\KAFE", Amount = amount };

        // Act
        ImportResult result = await ImportAsync(api, CreateRequest(accountId, completed), cancellationToken);

        // Assert
        Assert.Equal(new ImportResult(added, known, removed), result);
    }

    /*
     * Этот тест проверяет, что операция в обработке остаётся, если новая выписка её день не охватывает.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsPendingOperation_OutsidePeriod()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _pending), cancellationToken);
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, CreateRequest(accountId, _expense with { Date = "10.12.2026" }), cancellationToken);

        // Assert
        Assert.Equal(new ImportResult(1, 0, 0), result);
    }

    /*
     * Этот тест проверяет категорию загруженной операции: своя по названию важнее категории банка.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false, false, null)]
    [InlineData(false, true, "Продукты")]
    [InlineData(true, false, "Своя")]
    [InlineData(true, true, "Своя")]
    public async Task Import_PicksCategory(bool hasOwn, bool useBankCategories, string? expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        if (hasOwn)
        {
            SaveOperationRequest own = new()
            {
                Kind = OperationKind.Expense,
                Date = new DateOnly(2026, 11, 1),
                Amount = 1m,
                AccountId = accountId,
                Category = "Своя",
                Title = "Magazin",
            };
            await api.CreateOperationAsync(own, cancellationToken);
        }

        // Act
        await ImportAsync(api, CreateRequest(accountId, _expense) with { UseBankCategories = useBankCategories }, cancellationToken);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Single().Category);
    }

    /*
     * Этот тест проверяет, что повторная загрузка с категориями банка заполняет пустые, а категория создаётся одна.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_FillsEmptyCategories_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, CreateRequest(null, _expense, _expense), cancellationToken);
        Guid accountId = await GetAccountIdAsync(api, cancellationToken);

        // Act
        await ImportAsync(api, CreateRequest(accountId, _expense, _expense) with { UseBankCategories = true }, cancellationToken);

        // Assert
        CategoryDetails[] categories = await api.GetAsync<CategoryDetails[]>("/api/categories", cancellationToken);
        Assert.Equal(["Продукты"], categories.Select(category => category.Name));
    }

    /*
     * Этот тест проверяет, что счёт выписки, который пользователь не выбрал, не загружается.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_SkipsAccount_WhenNotChosen()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportStatementRequest request = CreateRequest(null, _expense, _expense with { Account = StatementFile.OTHER_ACCOUNT });

        // Act
        ImportResult result = await ImportAsync(api, request, cancellationToken);

        // Assert
        Assert.Equal(new ImportResult(1, 0, 0), result);
    }

    /*
     * Этот тест проверяет, что загрузка отклоняется, если счёт выбран неверно.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("foreign")]
    [InlineData("unknown number")]
    [InlineData("no name")]
    [InlineData("no accounts")]
    [InlineData("repeated")]
    [InlineData("balance")]
    [InlineData("today")]
    public async Task Import_ReturnsBadRequest_WhenChoiceIsInvalid(string mistake)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid foreignId = await api.CreateAccountAsync("Чужая карта", 0m, cancellationToken, Guid.NewGuid());
        ImportStatementRequest request = CreateRequest(null, _expense);
        ImportAccountRequest account = request.Accounts[0];
        request = mistake switch
        {
            "foreign" => request with { Accounts = [account with { AccountId = foreignId }] },
            "unknown number" => request with { Accounts = [account with { Number = StatementFile.OTHER_ACCOUNT }] },
            "no name" => request with { Accounts = [account with { Name = " " }] },
            "no accounts" => request with { Accounts = [] },
            "repeated" => request with { Accounts = [account, account] },
            "balance" => request with { Accounts = [account with { Balance = 0.001m }] },
            _ => request with { Today = default },
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что причина отказа называет строку выписки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_NamesInvalidRow()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(_expense, _expense with { Amount = "0" }) };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, $"{URI}/preview", cancellationToken, request);

        // Assert
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Не удалось разобрать строку 3. Ничего не загружено.", problem.GetProperty("detail").GetString());
    }

    private static ImportStatementRequest CreateRequest(Guid? accountId, params StatementRow[] rows)
    {
        return CreateRequest(accountId, null, rows);
    }

    private static ImportStatementRequest CreateRequest(Guid? accountId, decimal? balance, params StatementRow[] rows)
    {
        return new ImportStatementRequest()
        {
            File = StatementFile.Create(rows),
            Today = _today,
            Accounts =
            [
                new ImportAccountRequest()
                {
                    Number = StatementFile.ACCOUNT,
                    AccountId = accountId,
                    Name = accountId is null ? "Альфа" : null,
                    Balance = balance,
                },
            ],
        };
    }

    private static Task<ImportResult> ImportAsync(ApiFixture api, ImportStatementRequest request, CancellationToken cancellationToken)
    {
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

    private static async Task<Guid> GetAccountIdAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken)).Single().Id;
    }
}
