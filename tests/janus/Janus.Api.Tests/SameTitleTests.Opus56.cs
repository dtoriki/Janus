/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется категория для всех операций с одинаковым названием в API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. С признаком категорию получают операции того же вида с тем же названием, а без признака — только сама операция.
 * 2. Операции с другим названием, другого вида и другого пользователя не меняются.
 * 3. Без категории признак ничего не меняет.
 * 4. Число операций считается по категориям, без указанной операции.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class SameTitleTests
{
    private const string TITLE = "Пятёрочка";
    private const string COUNTS_URI = "/api/operations/same-title?kind=Expense&title=" + TITLE;

    private static readonly DateOnly _today = new(2026, 12, 20);

    /*
     * Этот тест проверяет, какую категорию получает другая операция при изменении первой.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(TITLE, OperationKind.Expense, null, "Продукты", true, "Продукты")]
    [InlineData(TITLE, OperationKind.Expense, "Дом", "Продукты", true, "Продукты")]
    [InlineData(TITLE, OperationKind.Expense, "Дом", "Продукты", false, "Дом")]
    [InlineData(TITLE, OperationKind.Expense, "Дом", null, true, "Дом")]
    [InlineData(TITLE, OperationKind.Income, "Возврат", "Продукты", true, "Возврат")]
    [InlineData("пятёрочка", OperationKind.Expense, "Дом", "Продукты", true, "Дом")]
    [InlineData(null, OperationKind.Expense, "Дом", "Продукты", true, "Дом")]
    public async Task UpdateOperation_SetsCategoryOfOther(
        string? otherTitle, OperationKind otherKind, string? otherCategory, string? category, bool isForAll, string? expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid otherId = await api.CreateOperationAsync(CreateOperation(accountId, otherTitle, otherCategory, otherKind), cancellationToken);
        Guid id = await api.CreateOperationAsync(CreateOperation(accountId, TITLE, null), cancellationToken);
        SaveOperationRequest request = CreateOperation(accountId, TITLE, category) with { ApplyCategoryToSameTitle = isForAll };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{id}", cancellationToken, request);

        // Assert
        Assert.Equal(expected, (await GetOperationAsync(api, otherId, cancellationToken)).Category);
    }

    /*
     * Этот тест проверяет, что у двух операций без названия категория не становится общей.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateOperation_KeepsOther_WhenBothHaveNoTitle()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid otherId = await api.CreateOperationAsync(CreateOperation(accountId, null, "Дом"), cancellationToken);
        Guid id = await api.CreateOperationAsync(CreateOperation(accountId, null, null), cancellationToken);
        SaveOperationRequest request = CreateOperation(accountId, " ", "Продукты") with { ApplyCategoryToSameTitle = true };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{id}", cancellationToken, request);

        // Assert
        Assert.Equal("Дом", (await GetOperationAsync(api, otherId, cancellationToken)).Category);
    }

    /*
     * Этот тест проверяет, что новая операция тоже может поставить свою, ещё не созданную категорию прежним.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateOperation_SetsNewCategoryOfOther()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid otherId = await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Дом"), cancellationToken);

        // Act
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Продукты") with { ApplyCategoryToSameTitle = true }, cancellationToken);

        // Assert
        Assert.Equal("Продукты", (await GetOperationAsync(api, otherId, cancellationToken)).Category);
    }

    /*
     * Этот тест проверяет, что операция другого пользователя с тем же названием сохраняет категорию.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateOperation_KeepsForeignOperation()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid strangerId = Guid.NewGuid();
        Guid foreignAccountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken, strangerId);
        await api.CreateOperationAsync(CreateOperation(foreignAccountId, TITLE, "Дом"), cancellationToken, strangerId);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);

        // Act
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Продукты") with { ApplyCategoryToSameTitle = true }, cancellationToken);

        // Assert
        Assert.Contains("\"Дом\"", await ReadCountsAsync(api, strangerId, cancellationToken));
    }

    /*
     * Этот тест проверяет подсчёт: другое название, другой вид и сама операция в него не входят.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetSameTitleCounts_CountsOtherOperations_ByCategory()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Дом"), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Дом"), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, null), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, "Магнит", "Дом"), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, TITLE, null, OperationKind.Income), cancellationToken);
        Guid id = await api.CreateOperationAsync(CreateOperation(accountId, TITLE, "Дом"), cancellationToken);

        // Act
        SameTitleCount[] counts = await api.GetAsync<SameTitleCount[]>($"{COUNTS_URI}&exceptId={id}", cancellationToken);

        // Assert
        Assert.Equal([new SameTitleCount(null, 1), new SameTitleCount("Дом", 2)], counts.OrderBy(count => count.Count));
    }

    private static async Task<OperationDetails> GetOperationAsync(ApiFixture api, Guid id, CancellationToken cancellationToken)
    {
        OperationDetails[] operations = await api.GetAsync<OperationDetails[]>("/api/operations?from=2026-12-01&to=2026-12-31", cancellationToken);

        return operations.Single(operation => operation.Id == id);
    }

    private static async Task<string> ReadCountsAsync(ApiFixture api, Guid userId, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsync(HttpMethod.Get, COUNTS_URI, api.CreateToken(userId.ToString()), cancellationToken);
        SameTitleCount[]? counts = await response.Content.ReadFromJsonAsync<SameTitleCount[]>(cancellationToken);

        return string.Join(", ", counts!.Select(count => $"\"{count.Category}\""));
    }

    private static SaveOperationRequest CreateOperation(Guid accountId, string? title, string? category, OperationKind kind = OperationKind.Expense)
    {
        return new SaveOperationRequest()
        {
            Kind = kind,
            Date = _today,
            Amount = 5m,
            AccountId = accountId,
            Category = category,
            Title = title,
        };
    }
}
