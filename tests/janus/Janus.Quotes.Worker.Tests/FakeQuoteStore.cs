namespace Janus.Quotes.Worker.Tests;

// Запоминает записанные цены.
internal sealed class FakeQuoteStore : IQuoteStore
{
    public Dictionary<string, Quote> Quotes { get; } = [];

    public Task SaveAsync(IReadOnlyCollection<Quote> quotes, CancellationToken cancellationToken)
    {
        foreach (Quote quote in quotes)
        {
            Quotes[quote.Code] = quote;
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyDictionary<string, Quote>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyDictionary<string, Quote>>(Quotes);
    }
}
