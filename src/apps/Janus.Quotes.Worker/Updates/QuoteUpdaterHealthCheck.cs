using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

// Приложение без свежих цен отвечает на запросы как обычно, поэтому проверяется время последнего обновления.
internal sealed class QuoteUpdaterHealthCheck : IHealthCheck
{
    private static readonly TimeSpan _tolerance = TimeSpan.FromMinutes(4);

    private readonly QuoteUpdater _updater;
    private readonly QuoteUpdateOptions _options;
    private readonly TimeProvider _timeProvider;

    public QuoteUpdaterHealthCheck(QuoteUpdater updater, IOptions<QuoteUpdateOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(updater);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _updater = updater;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        TimeSpan silence = _timeProvider.GetUtcNow() - _updater.LastSuccessAt;

        return Task.FromResult(silence <= _options.Interval + _tolerance
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy($"Цены не обновляются уже {silence:g}."));
    }
}
