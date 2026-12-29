using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Janus.Api.Tests;

/*
 * Останавливает запросы к базе после закрытия. Остановленный запрос заканчивается, только если отменён его токен.
 */
internal sealed class QueryGate : DbCommandInterceptor
{
    private readonly TaskCompletionSource _stopped = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _isClosed;

    // Завершается, когда первый запрос остановлен.
    public Task Stopped => _stopped.Task;

    // Завершается, когда остановленный запрос отменён.
    public Task Cancelled => _cancelled.Task;

    public void Close()
    {
        _isClosed = true;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (!_isClosed)
        {
            return result;
        }

        _stopped.TrySetResult();
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            _cancelled.TrySetResult();

            throw;
        }

        return result;
    }
}
