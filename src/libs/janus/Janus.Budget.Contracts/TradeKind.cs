namespace Janus.Budget.Contracts;

/// <summary>
/// Вид сделки с ценной бумагой.
/// </summary>
public enum TradeKind
{
    /// <summary>
    /// Покупка: бумаг на счёте становится больше.
    /// </summary>
    Buy,

    /// <summary>
    /// Продажа: бумаг на счёте становится меньше.
    /// </summary>
    Sell,
}
