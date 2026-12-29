/*
 * Этот файл сгенерирован с помощью Claude Opus (5.6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется отмена запросов к базе в API, которые отдают наборы потоком.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Обрыв HTTP-запроса клиентом отменяет запрос к базе, который в это время выполняется.
 */
namespace Janus.Api.Tests;

public partial class RequestCancellationTests
{
    /*
     * Этот тест проверяет, что запрос к базе отменяется вместе с HTTP-запросом.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("/api/securities?text=share")]
    [InlineData("/api/securities/00000000-0000-0000-0000-000000000001/candles?from=2026-12-01&to=2026-12-20")]
    [InlineData("/api/accounts/00000000-0000-0000-0000-000000000001/holdings?on=2026-12-20")]
    [InlineData("/api/accounts/00000000-0000-0000-0000-000000000001/trades")]
    [InlineData("/api/accounts/00000000-0000-0000-0000-000000000001/values?from=2026-12-01&to=2026-12-20")]
    [InlineData("/api/accounts?on=2026-12-20")]
    [InlineData("/api/operations?from=2026-12-01&to=2026-12-20")]
    [InlineData("/api/operations/same-title?kind=Expense&title=x")]
    [InlineData("/api/categories")]
    [InlineData("/api/mcc")]
    [InlineData("/api/reports/balance?from=2026-12-01&to=2026-12-20")]
    public async Task AbortedRequest_CancelsQuery(string uri)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        using CancellationTokenSource abort = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        api.Queries.Close();
        Task<HttpResponseMessage> request = api.SendAsUserAsync(HttpMethod.Get, uri, abort.Token);
        await api.Queries.Stopped.WaitAsync(cancellationToken);

        // Act
        await abort.CancelAsync();
        await Task.WhenAny(request);
        Exception? exception = await Record.ExceptionAsync(() => api.Queries.Cancelled.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken));

        // Assert
        Assert.Null(exception);
    }
}
