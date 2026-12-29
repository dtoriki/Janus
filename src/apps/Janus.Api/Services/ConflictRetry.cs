using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Повторяет изменение, которому помешал другой запрос: тот же ключ уже занят или запись уже удалена.
 * Повтор читает данные заново и видит то, что сохранил другой запрос. Ошибка, которую повтор не устранил, остаётся ошибкой.
 */
internal static class ConflictRetry
{
    private const int MAX_ATTEMPTS = 3;

    // Действие должно само прочитать всё, что изменяет: перед повтором контекст забывает прочитанное.
    public static async Task<TResult> RunAsync<TResult>(JanusBudgetContext context, Func<Task<TResult>> action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await action().ConfigureAwait(false);
            }
            catch (Exception exception) when (attempt < MAX_ATTEMPTS && IsConflict(exception))
            {
                context.ChangeTracker.Clear();
            }
        }
    }

    // Взаимную блокировку двух запросов Npgsql сообщает как InvalidOperationException, внутри которой лежит ошибка сохранения.
    private static bool IsConflict(Exception exception)
    {
        return exception is DbUpdateException or InvalidOperationException { InnerException: DbUpdateException };
    }
}
