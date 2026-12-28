using Dtoriki.Data.Core.Entities;
using Janus.Budget.Contracts;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Покупка или продажа ценной бумаги на брокерском счёте.
/// </summary>
public sealed class TradeEntity : EntityBase<Guid>
{
    /// <summary>
    /// Возвращает или задаёт идентификатор владельца.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Возвращает или задаёт счёт.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Возвращает или задаёт идентификатор бумаги.
    /// </summary>
    public Guid SecurityId { get; set; }

    /// <summary>
    /// Возвращает или задаёт бумагу.
    /// </summary>
    public SecurityEntity? Security { get; set; }

    /// <summary>
    /// Возвращает или задаёт вид сделки.
    /// </summary>
    public TradeKind Kind { get; set; }

    /// <summary>
    /// Возвращает или задаёт день сделки.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Возвращает или задаёт число бумаг. Оно всегда больше нуля, направление определяет <see cref="Kind"/>.
    /// </summary>
    public int Quantity { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму сделки в рублях без комиссии, вместе с накопленным купонным доходом.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Возвращает или задаёт комиссию в рублях.
    /// </summary>
    public decimal Fee { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что сделка меняет деньги на счёте.
    /// </summary>
    public bool AffectsMoney { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="TradeEntity"/>.
    /// </summary>
    public TradeEntity() : base()
    {
    }
}
