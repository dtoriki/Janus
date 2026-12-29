using Janus.Quotes.Worker.Sources;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

/*
 * Раз в минуту записывает последние цены всех бумаг в хранилище, а раз в час обновляет справочник бумаг и курсы валют.
 * Сбой одного режима торгов не мешает остальным: их цены записываются, а этот режим запрашивается снова через минуту.
 */
internal sealed class QuoteUpdater : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly IQuoteStore _store;
    private readonly QuoteUpdateOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<QuoteUpdater> _logger;

    private Dictionary<string, decimal> _rates = [];
    private DateTimeOffset _nextRatesAt;
    private DateTimeOffset _nextDirectoryAt;
    private long _lastSuccessTicks;

    // Время, когда последний раз записаны цены всех режимов торгов. До первого раза — время создания службы.
    public DateTimeOffset LastSuccessAt => new(Interlocked.Read(ref _lastSuccessTicks), TimeSpan.Zero);

    public QuoteUpdater(
        IServiceScopeFactory serviceScopeFactory,
        IQuoteStore store,
        IOptions<QuoteUpdateOptions> options,
        TimeProvider timeProvider,
        ILogger<QuoteUpdater> logger)
    {
        ArgumentNullException.ThrowIfNull(serviceScopeFactory);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _serviceScopeFactory = serviceScopeFactory;
        _store = store;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
        _lastSuccessTicks = timeProvider.GetUtcNow().UtcTicks;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(_options.Interval, _timeProvider);
        try
        {
            do
            {
                await UpdateAsync(stoppingToken).ConfigureAwait(false);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Приложение останавливается.
        }
    }

    internal async Task UpdateAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = _serviceScopeFactory.CreateAsyncScope();

        await TryAsync(() => UpdateRatesAsync(scope.ServiceProvider, cancellationToken), "Курсы валют не получены.", cancellationToken).ConfigureAwait(false);
        await TryAsync(() => UpdateDirectoryAsync(scope.ServiceProvider, cancellationToken), "Справочник бумаг не обновлён.", cancellationToken).ConfigureAwait(false);

        bool isComplete = true;
        HashSet<string> codes = [];
        ExchangeClient exchange = scope.ServiceProvider.GetRequiredService<ExchangeClient>();
        foreach (ExchangeBoard board in _options.Boards)
        {
            isComplete &= await TryAsync(
                async () =>
                {
                    Quote[] quotes = await exchange.GetPricesAsync(board, cancellationToken)
                        .Where(price => codes.Add(price.Code))
                        .Select(CreateQuote)
                        .OfType<Quote>()
                        .ToArrayAsync(cancellationToken)
                        .ConfigureAwait(false);
                    await _store.SaveAsync(quotes, cancellationToken).ConfigureAwait(false);
                },
                $"Цены режима {board.Code} не обновлены.",
                cancellationToken).ConfigureAwait(false);
        }

        if (isComplete)
        {
            Interlocked.Exchange(ref _lastSuccessTicks, _timeProvider.GetUtcNow().UtcTicks);
        }
    }

    private async Task UpdateRatesAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (now < _nextRatesAt)
        {
            return;
        }

        _rates = await services.GetRequiredService<RatesClient>()
            .GetLatestAsync(cancellationToken)
            .ToDictionaryAsync(rate => rate.Currency, rate => rate.Rate, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        _nextRatesAt = now + _options.DirectoryInterval;
    }

    private async Task UpdateDirectoryAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (now < _nextDirectoryAt)
        {
            return;
        }

        int count = await services.GetRequiredService<SecurityDirectory>().UpdateAsync(cancellationToken).ConfigureAwait(false);
        _nextDirectoryAt = now + _options.DirectoryInterval;

        if (count > 0)
        {
            _logger.LogInformation("В справочнике бумаг обновлено записей: {Count}.", count);
        }
    }

    // Возвращает null, если номинал облигации в валюте, курс которой неизвестен.
    private Quote? CreateQuote(ExchangePrice price)
    {
        decimal rate = 1;
        if (RoublePrice.NeedsRate(price.Kind, price.FaceCurrency) && !_rates.TryGetValue(price.FaceCurrency, out rate))
        {
            return null;
        }

        return new Quote(
            price.Code,
            RoublePrice.Convert(price.Kind, price.Price, price.FaceValue, rate),
            price.AccruedInterest,
            Convert(price.PreviousPrice),
            price.PricedAt,
            Convert(price.Open),
            Convert(price.High),
            Convert(price.Low));

        decimal? Convert(decimal? value)
        {
            return value is null ? null : RoublePrice.Convert(price.Kind, value.Value, price.FaceValue, rate);
        }
    }

    private async Task<bool> TryAsync(Func<Task> action, string failureMessage, CancellationToken cancellationToken)
    {
        try
        {
            await action().ConfigureAwait(false);

            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "{Failure} Будет повтор.", failureMessage);

            return false;
        }
    }
}
