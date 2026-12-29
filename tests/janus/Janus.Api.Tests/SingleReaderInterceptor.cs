using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Janus.Api.Tests;

/*
 * Запрещает контексту новый запрос, пока не дочитан предыдущий. PostgreSQL в таком случае отвечает ошибкой, а SQLite разрешает,
 * поэтому без этой проверки тесты не заметили бы запрос внутри чтения IAsyncEnumerable.
 */
internal sealed class SingleReaderInterceptor : DbCommandInterceptor
{
    private readonly ConcurrentDictionary<Guid, string> _openReaders = new();

    public bool HasOpenReaders => !_openReaders.IsEmpty;

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        Check(command, eventData);

        return result;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        Check(command, eventData);

        return ValueTask.FromResult(result);
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        _openReaders[eventData.Context!.ContextId.InstanceId] = command.CommandText;

        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        return ValueTask.FromResult(ReaderExecuted(command, eventData, result));
    }

    public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
    {
        _openReaders.TryRemove(eventData.Context!.ContextId.InstanceId, out _);

        return result;
    }

    private void Check(DbCommand command, CommandEventData eventData)
    {
        if (_openReaders.TryGetValue(eventData.Context!.ContextId.InstanceId, out string? open))
        {
            throw new InvalidOperationException($"Запрос выполнен, пока не дочитан предыдущий.\nПредыдущий: {open}\nНовый: {command.CommandText}");
        }
    }
}
