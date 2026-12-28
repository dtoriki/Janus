namespace Janus.Quotes.Worker.Sources;

/// <summary>
/// Режим торгов Московской биржи.
/// </summary>
public sealed class ExchangeBoard
{
    /// <summary>
    /// Возвращает или задаёт рынок: <c>shares</c> для акций и фондов, <c>bonds</c> для облигаций.
    /// </summary>
    public string Market { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт код режима.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ExchangeBoard"/>.
    /// </summary>
    public ExchangeBoard()
    {
    }
}
