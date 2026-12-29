using System.Runtime.CompilerServices;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

/*
 * Раз в минуту ищет бумаги, которым нужны цены закрытия. Новая бумага обрабатывается сразу, а появилась ли вчерашняя цена
 * у остальных, проверяется раз в час. Работает отдельно от последних цен, чтобы долгая загрузка их не задерживала.
 */
internal sealed class PriceHistoryUpdater : BackgroundService
{
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private readonly QuoteUpdateOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PriceHistoryUpdater> _logger;
    private readonly Dictionary<Guid, DateTimeOffset> _checkedAt = [];

    public PriceHistoryUpdater(
        IServiceScopeFactory serviceScopeFactory,
        IOptions<QuoteUpdateOptions> options,
        TimeProvider timeProvider,
        ILogger<PriceHistoryUpdater> logger)
    {
        ArgumentNullException.ThrowIfNull(serviceScopeFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        _serviceScopeFactory = serviceScopeFactory;
        _options = options.Value;
        _timeProvider = timeProvider;
        _logger = logger;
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
        try
        {
            await foreach (PriceHistoryGap gap in FindGapsAsync(cancellationToken).ConfigureAwait(false))
            {
                await FillAsync(gap, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Не удалось узнать, каким бумагам нужны цены закрытия. Будет повтор.");
        }
    }

    private async IAsyncEnumerable<PriceHistoryGap> FindGapsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = _serviceScopeFactory.CreateAsyncScope();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        IAsyncEnumerable<PriceHistoryGap> gaps = scope.ServiceProvider.GetRequiredService<PriceHistory>()
            .FindGapsAsync(cancellationToken)
            .Where(gap => gap.IsNew || !_checkedAt.TryGetValue(gap.SecurityId, out DateTimeOffset checkedAt) || now - checkedAt >= _options.HistoryInterval);
        await foreach (PriceHistoryGap gap in gaps.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return gap;
        }
    }

    // У каждой бумаги свой контекст базы: ошибка одной не мешает сохранить остальные.
    private async Task FillAsync(PriceHistoryGap gap, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = _serviceScopeFactory.CreateAsyncScope();
        try
        {
            await scope.ServiceProvider.GetRequiredService<PriceHistory>().FillAsync(gap, cancellationToken).ConfigureAwait(false);
            _checkedAt[gap.SecurityId] = _timeProvider.GetUtcNow();
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Цены закрытия бумаги {SecurityId} не загружены. Будет повтор.", gap.SecurityId);
        }
    }
}
