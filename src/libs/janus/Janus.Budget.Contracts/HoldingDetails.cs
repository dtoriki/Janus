using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Бумага на брокерском счёте: сколько штук, во сколько они обошлись и сколько стоят.
/// </summary>
/// <param name="Security">Бумага с последней ценой.</param>
/// <param name="Quantity">Число бумаг.</param>
/// <param name="Cost">Сколько потрачено на эти бумаги вместе с комиссиями, в рублях. После продажи части уменьшается пропорционально.</param>
/// <param name="PreviousPrice">Цена одной бумаги в конце предыдущего торгового дня, в рублях, либо <see langword="null"/>, если она неизвестна.</param>
/// <param name="Fees">Комиссии за покупку этих бумаг, в рублях. Они уже входят в <paramref name="Cost"/>.</param>
public sealed record HoldingDetails(
    SecurityDetails Security,
    [property: Sensitive] long Quantity,
    decimal Cost,
    decimal? PreviousPrice = null,
    decimal Fees = 0)
{
    /// <summary>
    /// Возвращает стоимость бумаг в рублях. Если цены нет, она равна потраченному без комиссий.
    /// </summary>
    [JsonIgnore]
    public decimal Value => Security.Price is null ? Cost - Fees : decimal.Round(Security.Price.Value * Quantity, BudgetLimits.AMOUNT_SCALE);

    /// <summary>
    /// Возвращает прибыль с учётом комиссий: разницу между стоимостью и потраченным, в рублях.
    /// </summary>
    [JsonIgnore]
    public decimal Profit => Value - Cost;

    /// <summary>
    /// Возвращает прибыль без учёта комиссий, в рублях.
    /// </summary>
    [JsonIgnore]
    public decimal ProfitBeforeFees => Profit + Fees;

    /// <summary>
    /// Возвращает изменение стоимости с конца предыдущего торгового дня, в рублях. Если одной из цен нет, оно равно нулю.
    /// </summary>
    [JsonIgnore]
    public decimal DayChange => decimal.Round((Security.Price - PreviousPrice ?? 0) * Quantity, BudgetLimits.AMOUNT_SCALE);
}
