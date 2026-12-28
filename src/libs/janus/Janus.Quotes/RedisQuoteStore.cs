using System.Text.Json;
using StackExchange.Redis;

namespace Janus.Quotes;

/*
 * Все цены лежат в одном хеше Redis: поле — код бумаги, значение — JSON. Поэтому и запись, и чтение — одна команда.
 * Подключение создаётся при первом обращении и дальше восстанавливается само.
 */
internal sealed class RedisQuoteStore : IQuoteStore, IAsyncDisposable
{
    private const string KEY = "janus:quotes";
    private const string FAILURE_MESSAGE = "Хранилище цен недоступно.";

    private readonly Lazy<Task<ConnectionMultiplexer>> _connection;

    public RedisQuoteStore(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        ConfigurationOptions options = ConfigurationOptions.Parse(connectionString);
        // Без Redis приложение продолжает работать, а команды сразу завершаются ошибкой и не копятся в очереди.
        options.AbortOnConnectFail = false;
        options.BacklogPolicy = BacklogPolicy.FailFast;
        _connection = new Lazy<Task<ConnectionMultiplexer>>(() => ConnectionMultiplexer.ConnectAsync(options));
    }

    public async Task SaveAsync(IReadOnlyCollection<Quote> quotes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(quotes);

        if (quotes.Count == 0)
        {
            return;
        }

        HashEntry[] entries = quotes
            .Select(quote => new HashEntry(quote.Code, JsonSerializer.Serialize(quote)))
            .ToArray();
        await ExecuteAsync(
            async database =>
            {
                await database.HashSetAsync(KEY, entries).ConfigureAwait(false);

                return true;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<string, Quote>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codes);

        if (codes.Count == 0)
        {
            return new Dictionary<string, Quote>();
        }

        RedisValue[] fields = codes.Distinct().Select(code => (RedisValue)code).ToArray();
        RedisValue[] values = await ExecuteAsync(database => database.HashGetAsync(KEY, fields), cancellationToken).ConfigureAwait(false);

        return values
            .Where(value => value.HasValue)
            .Select(value => JsonSerializer.Deserialize<Quote>(value.ToString()))
            .OfType<Quote>()
            .ToDictionary(quote => quote.Code);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection.IsValueCreated)
        {
            ConnectionMultiplexer connection = await _connection.Value.ConfigureAwait(false);
            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    // Истечение времени в StackExchange.Redis — не RedisException, а TimeoutException.
    private async Task<T> ExecuteAsync<T>(Func<IDatabase, Task<T>> command, CancellationToken cancellationToken)
    {
        try
        {
            ConnectionMultiplexer connection = await _connection.Value.WaitAsync(cancellationToken).ConfigureAwait(false);

            return await command(connection.GetDatabase()).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            throw new QuoteStoreException(FAILURE_MESSAGE, exception);
        }
    }
}
