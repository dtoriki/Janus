/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется поиск по операциям API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Поиск по названию, категории, счёту, MCC и сумме без учёта регистра и буквы «ё».
 * 2. Несколько слов: подходит операция, в которой есть каждое.
 * 3. Чужие операции не находятся.
 * 4. Итоги считаются по всем найденным операциям, а не по переданной части.
 * 5. Части найденного идут от поздних операций к ранним.
 * 6. Недопустимый запрос отклоняется.
 */

using System.Net;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class OperationSearchTests
{
    private static readonly DateOnly _today = new(2026, 12, 20);

    /*
     * Этот тест проверяет, какие операции находит текст. Знаки «%» и «_» — обычные символы, а не шаблон.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("пятерочка", "Пятёрочка")]
    [InlineData("ПЯТЁР", "Пятёрочка")]
    [InlineData("развлечения", "Кино")]
    [InlineData("супермаркеты", "Пятёрочка")]
    [InlineData("5411", "Пятёрочка")]
    [InlineData("наличные", "Обмен")]
    [InlineData("1500", "Кино")]
    [InlineData("−1 500,50 ₽", "Кино")]
    [InlineData("1500,51", "")]
    [InlineData("349", "Пятёрочка")]
    [InlineData("карта пятерочка", "Пятёрочка")]
    [InlineData("кино пятерочка", "")]
    [InlineData("аванс", "Аванс")]
    [InlineData("%", "")]
    [InlineData("_", "")]
    public async Task Search_ReturnsMatchingOperations(string text, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        OperationSearchResult result = await SearchAsync(api, text, cancellationToken);

        // Assert
        Assert.Equal(expected, FormatTitles(result));
    }

    /*
     * Этот тест проверяет, что операции другого пользователя не попадают в найденное.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Search_IgnoresOperations_OfOtherUser()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Guid stranger = Guid.NewGuid();
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid account = await api.CreateAccountAsync("Чужой", 0m, cancellationToken, stranger);
        await api.CreateOperationAsync(CreateExpense(account, "Чужая", 10m), cancellationToken, stranger);

        // Act
        OperationSearchResult result = await SearchAsync(api, "чуж", cancellationToken);

        // Assert
        Assert.Equal(0, result.Count);
    }

    /*
     * Этот тест проверяет итоги: перевод входит только в число операций, а размер части на итоги не влияет.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Search_ReturnsTotals_OfAllFoundOperations()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        OperationSearchResult result = await SearchAsync(api, "карта", cancellationToken, "&limit=1");

        // Assert
        Assert.Equal((4, 20000m, 1850.40m, 1), (result.Count, result.Income, result.Expenses, result.Operations.Count));
    }

    /*
     * Этот тест проверяет следующую часть найденного: первая, самая поздняя операция — плановый платёж — пропущена.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Search_ReturnsNextPart_FromLatestToEarliest()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        OperationSearchResult result = await SearchAsync(api, "карта", cancellationToken, "&skip=1&limit=2");

        // Assert
        Assert.Equal("Пятёрочка,Кино", FormatTitles(result));
    }

    /*
     * Этот тест проверяет, что пустой или слишком длинный текст и недопустимая часть отклоняются.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", 0)]
    [InlineData("", 101)]
    [InlineData("&limit=201", 1)]
    [InlineData("&skip=-1", 1)]
    public async Task Search_ReturnsBadRequest_WhenRequestIsInvalid(string part, int length)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Get, $"/api/operations/search?text={new string('а', length)}{part}", cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static Task<OperationSearchResult> SearchAsync(ApiFixture api, string text, CancellationToken cancellationToken, string part = "")
    {
        return api.GetAsync<OperationSearchResult>($"/api/operations/search?text={Uri.EscapeDataString(text)}{part}", cancellationToken);
    }

    private static async Task FillAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        Guid card = await api.CreateAccountAsync("Карта", 0m, cancellationToken);
        Guid cash = await api.CreateAccountAsync("Наличные", 0m, cancellationToken);

        SaveOperationRequest[] operations =
        [
            CreateExpense(card, "Пятёрочка", 349.90m) with { Category = "Продукты", Mcc = "5411" },
            CreateExpense(card, "Кино", 1500.50m) with { Category = "Развлечения", Date = _today.AddDays(-1) },
            CreateExpense(card, "Обмен", 700m) with { Kind = OperationKind.Transfer, TargetAccountId = cash, Date = _today.AddYears(-3) },
            CreateExpense(card, "Аванс", 20000m) with { Kind = OperationKind.Income, Date = _today.AddDays(5) },
        ];

        foreach (SaveOperationRequest operation in operations)
        {
            await api.CreateOperationAsync(operation, cancellationToken);
        }
    }

    private static SaveOperationRequest CreateExpense(Guid accountId, string title, decimal amount)
    {
        return new SaveOperationRequest() { Kind = OperationKind.Expense, Date = _today, Amount = amount, AccountId = accountId, Title = title };
    }

    private static string FormatTitles(OperationSearchResult result)
    {
        return string.Join(',', result.Operations.Select(operation => operation.Title));
    }
}
