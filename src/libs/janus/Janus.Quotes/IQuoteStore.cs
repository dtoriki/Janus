namespace Janus.Quotes;

/// <summary>
/// Хранит последние цены бумаг, по одной на каждый код.
/// </summary>
public interface IQuoteStore
{
    /// <summary>
    /// Записывает цены поверх прежних. Цены остальных бумаг не меняются.
    /// </summary>
    /// <param name="quotes">Цены.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Задача, завершающаяся после записи.</returns>
    Task SaveAsync(IReadOnlyCollection<Quote> quotes, CancellationToken cancellationToken);

    /// <summary>
    /// Читает цены бумаг с указанными кодами.
    /// </summary>
    /// <param name="codes">Коды бумаг.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Найденные цены по кодам. Бумаг без цены в словаре нет.</returns>
    Task<IReadOnlyDictionary<string, Quote>> GetAsync(IReadOnlyCollection<string> codes, CancellationToken cancellationToken);
}
