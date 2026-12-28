using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Данные новой или изменяемой сделки.
/// </summary>
public sealed record SaveTradeRequest
{
    /// <summary>
    /// Возвращает или инициализирует брокерский счёт.
    /// </summary>
    public Guid AccountId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует бумагу.
    /// </summary>
    public Guid SecurityId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует вид сделки.
    /// </summary>
    [EnumDataType(typeof(TradeKind))]
    public TradeKind Kind { get; init; }

    /// <summary>
    /// Возвращает или инициализирует день сделки. Будущим он быть не может.
    /// </summary>
    public DateOnly Date { get; init; }

    /// <summary>
    /// Возвращает или инициализирует число бумаг.
    /// </summary>
    [Range(1, BudgetLimits.TRADE_QUANTITY_MAX)]
    public int Quantity { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму сделки в рублях без комиссии, у облигации — вместе с накопленным купонным доходом.
    /// </summary>
    public decimal Amount { get; init; }

    /// <summary>
    /// Возвращает или инициализирует комиссию в рублях.
    /// </summary>
    public decimal Fee { get; init; }

    /// <summary>
    /// Возвращает или инициализирует признак того, что сделка меняет деньги на счёте. Без него можно внести бумаги,
    /// купленные до того, как счёт появился в приложении.
    /// </summary>
    public bool AffectsMoney { get; init; } = true;
}
