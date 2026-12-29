/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются одинаковые запросы к API бюджета, пришедшие одновременно.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Повторная загрузка выписки сообщает, что операции уже загружены, и не создаёт лишних счетов.
 * 2. Повторное удаление возвращает 404.
 * 3. Новая категория создаётся один раз, а операции с ней сохраняются все.
 */

using System.Net;
using System.Net.Http.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class ConcurrentRepeatsTests
{
    private const string IMPORT_URI = "/api/statements/alfa-bank";
    private const string ACCOUNTS_URI = "/api/accounts?on=2026-12-27";
    private const string OPERATIONS_URI = "/api/operations?from=2026-12-01&to=2026-12-31";
    private const string CATEGORY = "Кафе";

    private static readonly DateOnly _date = new(2026, 12, 20);

    /*
     * Этот тест проверяет, что вторая из двух одновременных загрузок одной выписки находит операцию уже загруженной.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_ReturnsKnownCount_WhenSameStatementIsImportedMeanwhile(bool isExisting)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid? accountId = isExisting ? await api.CreateAccountAsync("Альфа", 0m, cancellationToken) : null;
        ImportStatementRequest request = CreateImport(accountId);
        api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, request));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, IMPORT_URI, cancellationToken, request);

        // Assert
        ImportResult? result = await response.Content.ReadFromJsonAsync<ImportResult>(cancellationToken);
        Assert.Equal(new ImportResult(0, 1, 0), result);
    }

    /*
     * Этот тест проверяет, что две одинаковые загрузки на новый счёт создают один счёт, одновременные они или нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_CreatesOneAccount_WhenRepeated(bool isConcurrent)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        ImportStatementRequest request = CreateImport(null);
        await RepeatAsync(api, isConcurrent, request, cancellationToken);

        // Act
        await SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, request);

        // Assert
        Assert.Single(await api.GetAsync<AccountDetails[]>(ACCOUNTS_URI, cancellationToken));
    }

    /*
     * Этот тест проверяет, что новый счёт, от которого в выписке есть только номер, тоже создаётся один раз.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_CreatesOneCounterpartyAccount_WhenRepeated(bool isConcurrent)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow transfer = new()
        {
            Description = $"Перевод на счёт {StatementFile.OTHER_ACCOUNT}",
            Card = null,
            Mcc = null,
            Category = "Переводы",
        };
        ImportStatementRequest request = CreateImport(null, transfer);
        request = request with
        {
            Accounts = [.. request.Accounts, new ImportAccountRequest() { Number = StatementFile.OTHER_ACCOUNT, Name = "Накопления" }],
        };
        await RepeatAsync(api, isConcurrent, request, cancellationToken);

        // Act
        await SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, request);

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>(ACCOUNTS_URI, cancellationToken);
        Assert.Equal(["Альфа", "Накопления"], accounts.Select(account => account.Name).Order());
    }

    /*
     * Этот тест проверяет, что удаление записи, которую в это же время удалил другой запрос, возвращает 404.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("operations")]
    [InlineData("categories")]
    [InlineData("accounts")]
    [InlineData("trades")]
    public async Task Delete_ReturnsNotFound_WhenDeletedMeanwhile(string resource)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid id = resource switch
        {
            "operations" => await api.CreateOperationAsync(CreateOperation(await api.CreateAccountAsync("Карта", 0m, cancellationToken)), cancellationToken),
            "categories" => await api.CreateCategoryAsync(OperationKind.Expense, CATEGORY, cancellationToken),
            "accounts" => await api.CreateAccountAsync("Карта", 0m, cancellationToken),
            _ => await CreateTradeAsync(api, cancellationToken),
        };
        string uri = $"/api/{resource}/{id}";
        api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Delete, uri, cancellationToken));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Delete, uri, cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что загруженная из выписки операция удаляется вместе со строками выписки и при одновременном удалении.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Delete_ReturnsNotFound_WhenImportedOperationIsDeletedMeanwhile()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, CreateImport(null));
        OperationDetails operation = (await api.GetAsync<OperationDetails[]>(OPERATIONS_URI, cancellationToken)).Single();
        string uri = $"/api/operations/{operation.Id}";
        api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Delete, uri, cancellationToken));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Delete, uri, cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что обе одновременные операции с одной новой категорией сохранены с этой категорией.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateOperation_UsesCategory_WhenCreatedMeanwhile()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveOperationRequest request = CreateOperation(await api.CreateAccountAsync("Карта", 0m, cancellationToken)) with { Category = CATEGORY };
        api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Post, "/api/operations", cancellationToken, request));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/operations", cancellationToken, request);

        // Assert
        OperationDetails[] operations = await api.GetAsync<OperationDetails[]>(OPERATIONS_URI, cancellationToken);
        Assert.Equal([CATEGORY, CATEGORY], operations.Select(operation => operation.Category));
    }

    /*
     * Этот тест проверяет, что правка операции берёт категорию, которую в это же время создал другой запрос.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateOperation_UsesCategory_WhenCreatedMeanwhile()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveOperationRequest request = CreateOperation(await api.CreateAccountAsync("Карта", 0m, cancellationToken));
        Guid id = await api.CreateOperationAsync(request, cancellationToken);
        api.Rival.SendBeforeSaving(() => api.CreateCategoryAsync(OperationKind.Expense, CATEGORY, cancellationToken));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Put, $"/api/operations/{id}", cancellationToken, request with { Category = CATEGORY });

        // Assert
        OperationDetails[] operations = await api.GetAsync<OperationDetails[]>(OPERATIONS_URI, cancellationToken);
        Assert.Equal([CATEGORY], operations.Select(operation => operation.Category));
    }

    /*
     * Этот тест проверяет, что создание категории, которую в это же время создал другой запрос, отклоняется как повтор.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateCategory_ReturnsConflict_WhenCreatedMeanwhile()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveCategoryRequest request = new() { Kind = OperationKind.Expense, Name = CATEGORY };
        api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Post, "/api/categories", cancellationToken, request));

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/categories", cancellationToken, request);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    // Первая из двух загрузок: до второй или во время неё.
    private static async Task RepeatAsync(ApiFixture api, bool isConcurrent, ImportStatementRequest request, CancellationToken cancellationToken)
    {
        if (isConcurrent)
        {
            api.Rival.SendBeforeSaving(() => SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, request));
        }
        else
        {
            await SendAsync(api, HttpMethod.Post, IMPORT_URI, cancellationToken, request);
        }
    }

    private static async Task SendAsync(ApiFixture api, HttpMethod method, string uri, CancellationToken cancellationToken, object? body = null)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(method, uri, cancellationToken, body);
        response.EnsureSuccessStatusCode();
    }

    private static ImportStatementRequest CreateImport(Guid? accountId, StatementRow? row = null)
    {
        return new ImportStatementRequest()
        {
            File = StatementFile.Create(row ?? new StatementRow()),
            Today = new DateOnly(2026, 12, 27),
            Accounts =
            [
                new ImportAccountRequest() { Number = StatementFile.ACCOUNT, AccountId = accountId, Name = accountId is null ? "Альфа" : null },
            ],
        };
    }

    private static SaveOperationRequest CreateOperation(Guid accountId)
    {
        return new SaveOperationRequest() { Kind = OperationKind.Expense, Date = _date, Amount = 100m, AccountId = accountId };
    }

    private static async Task<Guid> CreateTradeAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        Guid accountId = Guid.NewGuid();
        TradeEntity trade = new()
        {
            Id = Guid.NewGuid(),
            UserId = api.UserId,
            AccountId = accountId,
            Kind = TradeKind.Buy,
            Date = _date,
            Quantity = 1,
            Amount = 100m,
        };
        SecurityEntity security = new() { Id = Guid.NewGuid(), Code = "TEST", Name = "Тест", FullName = "Тест" };
        trade.SecurityId = security.Id;

        await api.ExecuteAsync(async provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            context.Accounts.Add(new AccountEntity() { Id = accountId, UserId = api.UserId, Name = "Брокерский" });
            context.BrokerageAccounts.Add(new BrokerageAccountEntity() { Id = accountId });
            context.Securities.Add(security);
            context.Trades.Add(trade);

            return await context.SaveChangesAsync(cancellationToken);
        });

        return trade.Id;
    }
}
