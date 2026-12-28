/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы Quote, RedisQuoteStore и регистрация хранилища цен.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Полная цена включает накопленный купонный доход.
 * 2. Недоступный Redis даёт QuoteStoreException, а пустой запрос к нему не обращается.
 * 3. Без строки подключения приложение не запускается.
 */

using Janus.Quotes.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Quotes.Tests;

public partial class QuoteStoreTests
{
    // По этому адресу никто не отвечает, а ждать ответа дольше незачем.
    private const string UNAVAILABLE = "127.0.0.1:1,connectTimeout=200,syncTimeout=200,asyncTimeout=200,connectRetry=0";

    private static readonly Quote _quote = new("BOND", 950.5m, 12.25m, 940m, DateTimeOffset.UnixEpoch);

    /*
     * Этот тест проверяет, что покупатель облигации платит и накопленный купонный доход.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void FullPrice_IncludesAccruedInterest()
    {
        // Arrange
        Quote quote = _quote;

        // Act
        decimal price = quote.FullPrice;

        // Assert
        Assert.Equal(962.75m, price);
    }

    /*
     * Этот тест проверяет, что об отсутствии связи при записи говорит собственное исключение библиотеки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task SaveAsync_Throws_IfStoreIsUnavailable()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using RedisQuoteStore store = new(UNAVAILABLE);

        // Act
        Exception? exception = await Record.ExceptionAsync(() => store.SaveAsync([_quote], cancellationToken));

        // Assert
        Assert.IsType<QuoteStoreException>(exception);
    }

    /*
     * Этот тест проверяет, что об отсутствии связи при чтении говорит собственное исключение библиотеки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAsync_Throws_IfStoreIsUnavailable()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using RedisQuoteStore store = new(UNAVAILABLE);

        // Act
        Exception? exception = await Record.ExceptionAsync(() => store.GetAsync(["BOND"], cancellationToken));

        // Assert
        Assert.IsType<QuoteStoreException>(exception);
    }

    /*
     * Этот тест проверяет, что без кодов ответ пустой и хранилище не нужно.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAsync_ReturnsNothing_WithoutCodes()
    {
        // Arrange
        await using RedisQuoteStore store = new(UNAVAILABLE);

        // Act
        IReadOnlyDictionary<string, Quote> quotes = await store.GetAsync([], TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(quotes);
    }

    /*
     * Этот тест проверяет, что о пропущенной строке подключения становится известно при запуске.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void AddJanusQuotes_Throws_WithoutConnectionString()
    {
        // Arrange
        ServiceCollection services = new();
        IConfiguration configuration = new ConfigurationBuilder().Build();

        // Act
        Exception? exception = Record.Exception(() => services.AddJanusQuotes(configuration));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
    }
}
