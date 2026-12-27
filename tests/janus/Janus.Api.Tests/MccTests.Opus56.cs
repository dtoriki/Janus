/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются коды MCC операций в API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Код из четырёх цифр принимается, остальные значения и код у перевода отклоняются.
 * 2. Справочник одинаков для всех и содержит правильные коды с названиями.
 * 3. Отчёт о движении денег складывает операции с одним кодом, даже если их категории разные.
 * 4. По коду находится категория последней операции того же вида и того же пользователя.
 */

using System.Net;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class MccTests
{
    private const string MCC = "5411";

    private static readonly DateOnly _today = new(2026, 12, 20);

    /*
     * Этот тест проверяет, какой код можно сохранить у операции.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense, MCC, HttpStatusCode.OK)]
    [InlineData(OperationKind.Expense, "0742", HttpStatusCode.OK)]
    [InlineData(OperationKind.Expense, "", HttpStatusCode.OK)]
    [InlineData(OperationKind.Expense, "541", HttpStatusCode.BadRequest)]
    [InlineData(OperationKind.Expense, "54111", HttpStatusCode.BadRequest)]
    [InlineData(OperationKind.Expense, "54a1", HttpStatusCode.BadRequest)]
    [InlineData(OperationKind.Transfer, null, HttpStatusCode.OK)]
    [InlineData(OperationKind.Transfer, MCC, HttpStatusCode.BadRequest)]
    public async Task CreateOperation_ReturnsStatus_DependingOnMcc(OperationKind kind, string? mcc, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid targetId = await api.CreateAccountAsync("Наличные", 0m, cancellationToken);
        SaveOperationRequest request = CreateOperation(accountId, kind, null, mcc) with
        {
            TargetAccountId = kind == OperationKind.Transfer ? targetId : null,
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/operations", cancellationToken, request);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет запись справочника о супермаркетах.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetMccs_ContainsSupermarkets()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        MccDetails[] mccs = await api.GetAsync<MccDetails[]>("/api/mcc", cancellationToken);

        // Assert
        Assert.Contains(new MccDetails(MCC, "Супермаркеты", "Supermarkets"), mccs);
    }

    /*
     * Этот тест проверяет, что справочник знает российские коды, которых нет в международном стандарте, и коды переводов.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("3990", "Экосистема Яндекса", "Yandex ecosystem")]
    [InlineData("3991", "Экосистема Сбера", "Sber ecosystem")]
    [InlineData("6538", "Перевод с карты", "Transfer from a card")]
    [InlineData("9390", "Госуслуги", "Gosuslugi public services")]
    public async Task GetMccs_ContainsCode(string code, string name, string englishName)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        MccDetails[] mccs = await api.GetAsync<MccDetails[]>("/api/mcc", cancellationToken);

        // Assert
        Assert.Contains(new MccDetails(code, name, englishName), mccs);
    }

    /*
     * Этот тест проверяет, что в справочнике нет неверных кодов и пустых названий.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetMccs_ReturnsOnlyValidEntries()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        MccDetails[] mccs = await api.GetAsync<MccDetails[]>("/api/mcc", cancellationToken);

        // Assert
        Assert.DoesNotContain(mccs, mcc => !MccCode.IsValid(mcc.Code)
            || string.IsNullOrWhiteSpace(mcc.Name)
            || string.IsNullOrWhiteSpace(mcc.EnglishName));
    }

    /*
     * Этот тест проверяет суммы по MCC: две категории с одним кодом складываются, операция без кода остаётся отдельной.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_ReturnsMccTotals_AcrossCategories()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Продукты", MCC), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Дом", MCC), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Дом", null), cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal([new MccTotal(MCC, 10m), new MccTotal(null, 5m)], report.ExpensesByMcc);
    }

    /*
     * Этот тест проверяет, что категории складываются без учёта MCC: у одной категории могут быть разные коды.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_ReturnsCategoryTotals_AcrossMccs()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Дом", MCC), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Дом", "5812"), cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal([new CategoryTotal("Дом", 10m)], report.Expenses);
    }

    /*
     * Этот тест проверяет, что берётся категория последней по дате операции, а операция без категории не учитывается.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task FindCategoryByMcc_ReturnsCategory_OfLatestOperation()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Продукты", MCC), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Дом", MCC, -5), cancellationToken);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, null, MCC, 1), cancellationToken);

        // Act
        CategoryDetails category = await api.GetAsync<CategoryDetails>($"/api/categories/by-mcc/{MCC}?kind=Expense", cancellationToken);

        // Assert
        Assert.Equal("Продукты", category.Name);
    }

    /*
     * Этот тест проверяет, что другой код, другой вид операции и операции другого пользователя категорию не дают.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("5812", OperationKind.Expense, false)]
    [InlineData(MCC, OperationKind.Income, false)]
    [InlineData(MCC, OperationKind.Expense, true)]
    public async Task FindCategoryByMcc_ReturnsNoContent_WhenNothingMatches(string mcc, OperationKind kind, bool isForeign)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid? ownerId = isForeign ? Guid.NewGuid() : null;
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken, ownerId);
        await api.CreateOperationAsync(CreateOperation(accountId, OperationKind.Expense, "Продукты", MCC), cancellationToken, ownerId);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Get, $"/api/categories/by-mcc/{mcc}?kind={kind}", cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static SaveOperationRequest CreateOperation(Guid accountId, OperationKind kind, string? category, string? mcc, int day = 0)
    {
        return new SaveOperationRequest()
        {
            Kind = kind,
            Date = _today.AddDays(day),
            Amount = 5m,
            AccountId = accountId,
            Category = category,
            Mcc = mcc,
        };
    }
}
