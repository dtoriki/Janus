using System.Runtime.CompilerServices;

namespace Janus.ServiceDefaults;

/// <summary>
/// Предоставляет методы расширения для наборов, которые контроллеры отдают клиенту.
/// </summary>
public static class AsyncEnumerableExtensions
{
    /// <summary>
    /// Читает набор целиком и только потом отдаёт его элементы.
    /// </summary>
    /// <typeparam name="TItem">Тип элемента.</typeparam>
    /// <param name="source">Набор, который читается из базы.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Те же элементы в том же порядке.</returns>
    /// <remarks>
    /// Соединение с базой возвращается в пул до отправки ответа, поэтому клиент с медленным интернетом его не занимает.
    /// Весь набор находится в памяти, пока ответ не отправлен.
    /// </remarks>
    /// <exception cref="OperationCanceledException">Выбрасывается при чтении набора, если операция отменена.</exception>
    public static async IAsyncEnumerable<TItem> BufferAsync<TItem>(
        this IAsyncEnumerable<TItem> source,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Массив нужен: пока чтение не закончено, соединение с базой занято.
        TItem[] items = await source.ToArrayAsync(cancellationToken).ConfigureAwait(false);
        foreach (TItem item in items)
        {
            yield return item;
        }
    }
}
