namespace Janus.Quotes;

/// <summary>
/// Ошибка обращения к хранилищу цен: оно недоступно или не ответило вовремя.
/// </summary>
public sealed class QuoteStoreException : Exception
{
    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="QuoteStoreException"/>.
    /// </summary>
    /// <param name="message">Сообщение об ошибке.</param>
    /// <param name="innerException">Исходная ошибка.</param>
    public QuoteStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
