using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Janus.Api.Tests;

/*
 * Выполняет заданный запрос целиком, когда другой запрос уже прочитал данные, но ещё не сохранил изменения.
 * Так одновременные запросы идут в одном и том же порядке при каждом запуске.
 *
 * Внутри транзакции второй запрос по тому же подключению SQLite невозможен. PostgreSQL в этом случае отклонил бы сохранение,
 * поэтому транзакция откатывается, а сохранение заканчивается той же ошибкой.
 */
internal sealed class RivalRequest : SaveChangesInterceptor
{
    private Func<Task>? _send;

    // Запрос выполняется один раз, перед ближайшим сохранением.
    public void SendBeforeSaving(Func<Task> send)
    {
        _send = send;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _send, null) is not { } send)
        {
            return result;
        }

        if (eventData.Context!.Database.CurrentTransaction is not { } transaction)
        {
            await send();

            return result;
        }

        await transaction.RollbackAsync(cancellationToken);
        await send();

        throw new DbUpdateException("Данные изменены другим запросом.");
    }
}
