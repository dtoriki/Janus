namespace Janus.Budget.Data.Entities;

/// <summary>
/// Цены одной бумаги за один торговый день.
/// </summary>
public sealed class SecurityPriceEntity
{
    /// <summary>
    /// Возвращает или задаёт идентификатор бумаги.
    /// </summary>
    public Guid SecurityId { get; set; }

    /// <summary>
    /// Возвращает или задаёт торговый день.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Возвращает или задаёт цену закрытия одной бумаги в рублях, без накопленного купонного дохода.
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Возвращает или задаёт цену первой сделки дня в рублях, без накопленного купонного дохода.
    /// </summary>
    public decimal Open { get; set; }

    /// <summary>
    /// Возвращает или задаёт наибольшую цену дня в рублях, без накопленного купонного дохода.
    /// </summary>
    public decimal High { get; set; }

    /// <summary>
    /// Возвращает или задаёт наименьшую цену дня в рублях, без накопленного купонного дохода.
    /// </summary>
    public decimal Low { get; set; }

    /// <summary>
    /// Возвращает или задаёт накопленный купонный доход одной бумаги в рублях. У акций и фондов он равен нулю.
    /// </summary>
    public decimal AccruedInterest { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SecurityPriceEntity"/>.
    /// </summary>
    public SecurityPriceEntity()
    {
    }
}
