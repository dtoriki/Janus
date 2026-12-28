/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс BudgetClient.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Адреса запросов и язык, на котором API называет причину отказа.
 * 2. Результат записи: успех, отказ с причиной и ошибка без причины.
 * 3. Категория по коду MCC: найденная и отсутствующая.
 * 4. Загрузка выписки: итог или причина отказа.
 * 5. Название операции в адресе запроса.
 * 6. Запросы раздела «Счета»: отбор по счёту, закрытие и открытие.
 * 7. Запросы брокерского счёта: стоимость по дням, поиск бумаг и сделки.
 * 8. Запрос всех данных об операции.
 */

using System.Globalization;
using System.Net;
using System.Text;
using Janus.Budget.Contracts;
using Janus.Web.Services;

namespace Janus.Web.Tests;

public partial class BudgetClientTests
{
    private static readonly Guid _id = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private HttpRequestMessage? _request;

    /*
     * Этот тест проверяет адрес запроса операций: даты не зависят от языка страницы.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task GetOperationsAsync_SendsDates_InInvariantFormat()
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru");
        BudgetClient client = CreateClient(HttpStatusCode.OK, "[]", "application/json");

        // Act
        await client.GetOperationsAsync(DateOnly.MinValue, new DateOnly(2026, 12, 26), oldestFirst: true, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("/api/operations?from=0001-01-01&to=2026-12-26&oldestFirst=true", _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет адрес запроса всех данных об операции.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task GetOperationCardAsync_SendsId()
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.OK, "{}", "application/json");

        // Act
        await Record.ExceptionAsync(() => client.GetOperationCardAsync(_id, TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal("/api/operations/11111111-1111-1111-1111-111111111111", _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет, что знаки искомого текста не меняют адрес запроса.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task SearchOperationsAsync_EscapesText()
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.OK, """{"count":0,"income":0,"expenses":0,"operations":[]}""", "application/json");

        // Act
        await client.SearchOperationsAsync("H&M +50", 50, 25, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("/api/operations/search?text=H%26M%20%2B50&skip=50&limit=25", _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет, что знаки «&» и «+» в названии не портят адрес, а у новой операции нет идентификатора.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "/api/operations/same-title?kind=Expense&title=M%26M%2B")]
    [InlineData(true, "/api/operations/same-title?kind=Expense&title=M%26M%2B&exceptId=11111111-1111-1111-1111-111111111111")]
    public async Task GetSameTitleCountsAsync_EscapesTitle(bool isExisting, string expected)
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.OK, "[]", "application/json");

        // Act
        await client.GetSameTitleCountsAsync(OperationKind.Expense, "M&M+", isExisting ? _id : null, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет, что счёт попадает в запрос остатков, только если он указан.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "/api/reports/balance?from=2026-12-26&to=2026-12-26")]
    [InlineData(true, "/api/reports/balance?from=2026-12-26&to=2026-12-26&accountId=11111111-1111-1111-1111-111111111111")]
    public async Task GetBalancesAsync_SendsAccount_IfSpecified(bool hasAccount, string expected)
    {
        // Arrange
        DateOnly day = new(2026, 12, 26);
        BudgetClient client = CreateClient(HttpStatusCode.OK, "[]", "application/json");

        // Act
        await client.GetBalancesAsync(day, day, TestContext.Current.CancellationToken, hasAccount ? _id : null)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет запросы закрытия и открытия счёта.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, "PUT /api/accounts/11111111-1111-1111-1111-111111111111/closed?on=2026-12-26")]
    [InlineData(false, "DELETE /api/accounts/11111111-1111-1111-1111-111111111111/closed")]
    public async Task ChangeClosedMark_ChoosesRequest(bool isClosing, string expected)
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.NoContent);

        // Act
        await (isClosing ? client.CloseAccountAsync(_id, new DateOnly(2026, 12, 26)) : client.ReopenAccountAsync(_id));

        // Assert
        Assert.Equal(expected, $"{_request?.Method} {_request?.RequestUri?.PathAndQuery}");
    }

    /*
     * Этот тест проверяет, что пустой ответ API означает отсутствие категории для кода MCC.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(HttpStatusCode.OK, """{"id":"11111111-1111-1111-1111-111111111111","kind":0,"name":"Кафе"}""", "Кафе")]
    [InlineData(HttpStatusCode.NoContent, "", null)]
    public async Task FindCategoryByMccAsync_ReturnsCategory_IfFound(HttpStatusCode status, string body, string? expected)
    {
        // Arrange
        BudgetClient client = CreateClient(status, body, "application/json");

        // Act
        CategoryDetails? category = await client.FindCategoryByMccAsync(OperationKind.Expense, "5812", TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, category?.Name);
    }

    /*
     * Этот тест проверяет, что загрузка выписки возвращает либо итог, либо причину отказа.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(HttpStatusCode.OK, """{"addedCount":2,"knownCount":1,"removedCount":0}""", "application/json", 2, null)]
    [InlineData(HttpStatusCode.BadRequest, """{"detail":"Причина"}""", "application/problem+json", null, "Причина")]
    public async Task ImportStatementAsync_ReturnsResultOrReason(HttpStatusCode status, string body, string mediaType, int? added, string? failure)
    {
        // Arrange
        BudgetClient client = CreateClient(status, body, mediaType);

        // Act
        (ImportResult? result, string? reason) = await client.ImportStatementAsync(new ImportStatementRequest());

        // Assert
        Assert.Equal((added, failure), (result?.AddedCount, reason));
    }

    /*
     * Этот тест проверяет, что новая запись создаётся, а существующая изменяется по своему адресу.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "POST /api/accounts")]
    [InlineData(true, "PUT /api/accounts/11111111-1111-1111-1111-111111111111")]
    public async Task SaveAccountAsync_ChoosesRequest(bool isExisting, string expected)
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.NoContent);

        // Act
        await client.SaveAccountAsync(isExisting ? _id : null, new SaveAccountRequest() { Name = "Карта" });

        // Assert
        Assert.Equal(expected, $"{_request?.Method} {_request?.RequestUri?.PathAndQuery}");
    }

    /*
     * Этот тест проверяет, что причина отказа запрашивается на языке страницы.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task SaveAccountAsync_SendsPageLanguage()
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
        BudgetClient client = CreateClient(HttpStatusCode.NoContent);

        // Act
        await client.SaveAccountAsync(null, new SaveAccountRequest() { Name = "Карта" });

        // Assert
        Assert.Equal("en", _request?.Headers.AcceptLanguage.ToString());
    }

    /*
     * Этот тест проверяет, что причина отказа от API доходит до страницы.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task DeleteAccountAsync_ReturnsReason_WhenApiRefuses()
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.Conflict, """{"detail":"Есть операции"}""", "application/problem+json");

        // Act
        string? failure = await client.DeleteAccountAsync(_id);

        // Assert
        Assert.Equal("Есть операции", failure);
    }

    /*
     * Этот тест проверяет, что удаление уже удалённой операции считается успехом.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task DeleteOperationAsync_ReturnsNull_WhenOperationIsAlreadyDeleted()
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.NotFound);

        // Act
        string? failure = await client.DeleteOperationAsync(_id);

        // Assert
        Assert.Null(failure);
    }

    /*
     * Этот тест проверяет, что ошибка сервера без причины не выглядит как успех.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task DeleteOperationAsync_Throws_WhenReasonIsUnknown()
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.BadGateway);

        // Act
        Task<string?> action = client.DeleteOperationAsync(_id);

        // Assert
        await Assert.ThrowsAsync<HttpRequestException>(() => action);
    }

    /*
     * Этот тест проверяет адреса запросов брокерского счёта. Знаки искомого текста адрес не меняют.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("holdings", "/api/accounts/11111111-1111-1111-1111-111111111111/holdings?on=2026-12-28")]
    [InlineData("trades", "/api/accounts/11111111-1111-1111-1111-111111111111/trades")]
    [InlineData("values", "/api/accounts/11111111-1111-1111-1111-111111111111/values?from=0001-01-01&to=2026-12-28")]
    [InlineData("candles", "/api/securities/11111111-1111-1111-1111-111111111111/candles?from=0001-01-01&to=2026-12-28")]
    [InlineData("search", "/api/securities?text=A%26B")]
    public async Task BrokerageRequests_HaveAddresses(string request, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DateOnly today = new(2026, 12, 28);
        BudgetClient client = CreateClient(HttpStatusCode.OK, "[]", "application/json");
        IAsyncEnumerable<object> items = request switch
        {
            "holdings" => client.GetHoldingsAsync(_id, today, cancellationToken),
            "trades" => client.GetTradesAsync(_id, cancellationToken),
            "values" => client.GetAccountValuesAsync(_id, DateOnly.MinValue, today, cancellationToken),
            "candles" => client.GetSecurityCandlesAsync(_id, DateOnly.MinValue, today, cancellationToken),
            _ => client.SearchSecuritiesAsync("A&B", cancellationToken),
        };

        // Act
        await items.ToArrayAsync(cancellationToken);

        // Assert
        Assert.Equal(expected, _request?.RequestUri?.PathAndQuery);
    }

    /*
     * Этот тест проверяет, что новая сделка создаётся, а существующая изменяется.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "POST /api/trades")]
    [InlineData(true, "PUT /api/trades/11111111-1111-1111-1111-111111111111")]
    public async Task SaveTradeAsync_SelectsMethod(bool isExisting, string expected)
    {
        // Arrange
        BudgetClient client = CreateClient(HttpStatusCode.OK);

        // Act
        await client.SaveTradeAsync(isExisting ? _id : null, new SaveTradeRequest());

        // Assert
        Assert.Equal(expected, $"{_request?.Method} {_request?.RequestUri?.PathAndQuery}");
    }

    private BudgetClient CreateClient(HttpStatusCode status, string body = "", string mediaType = "text/plain")
    {
        StubHandler handler = new(request =>
        {
            _request = request;

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, mediaType) };
        });

        return new BudgetClient(new HttpClient(handler) { BaseAddress = new Uri("https://api.test") });
    }

    // Отвечает вместо API.
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(respond(request));
        }
    }
}
