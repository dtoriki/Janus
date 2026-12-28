using System.Text.Json.Serialization;

namespace Janus.Quotes;

/// <summary>
/// Последняя цена одной ценной бумаги в рублях.
/// </summary>
/// <param name="Code">Код бумаги на бирже.</param>
/// <param name="Price">Цена одной бумаги без накопленного купонного дохода.</param>
/// <param name="AccruedInterest">Накопленный купонный доход одной бумаги. У акций и фондов он равен нулю.</param>
/// <param name="PreviousPrice">Цена одной бумаги в конце предыдущего торгового дня без накопленного купонного дохода либо <see langword="null"/>, если она неизвестна.</param>
/// <param name="PricedAt">Время сделки, по которой известна цена.</param>
/// <param name="Open">Цена первой сделки того же дня без накопленного купонного дохода либо <see langword="null"/>, если она неизвестна.</param>
/// <param name="High">Наибольшая цена того же дня без накопленного купонного дохода либо <see langword="null"/>, если она неизвестна.</param>
/// <param name="Low">Наименьшая цена того же дня без накопленного купонного дохода либо <see langword="null"/>, если она неизвестна.</param>
public sealed record Quote(
    string Code,
    decimal Price,
    decimal AccruedInterest,
    decimal? PreviousPrice,
    DateTimeOffset PricedAt,
    decimal? Open = null,
    decimal? High = null,
    decimal? Low = null)
{
    /// <summary>
    /// Возвращает цену одной бумаги вместе с накопленным купонным доходом.
    /// </summary>
    [JsonIgnore]
    public decimal FullPrice => Price + AccruedInterest;
}
