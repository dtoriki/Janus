using Janus.Quotes;

namespace Janus.Api.Tests;

// Хранит цены в памяти. По команде теста отвечает ошибкой, как недоступный Redis.
internal sealed class FakeQuoteStore : IQuoteStore
{
    private readonly Dictionary<string, Quote> _quotes = [];

    public bool IsAvailable { get; set; } = true;

    public Task SaveAsync(IReadOnlyCollection<Quote> quotes, CancellationToken cancellationToken)
    {
        foreach (Quote quote in quotes)
        {
            _quotes[quote.Code] = quote;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<string, Quote>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        if (!IsAvailable)
        {
            throw new QuoteStoreException("Недоступно.", new TimeoutException());
        }

        return Task.FromResult<IReadOnlyDictionary<string, Quote>>(
            _quotes.Where(pair => codes.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value));
    }
}
