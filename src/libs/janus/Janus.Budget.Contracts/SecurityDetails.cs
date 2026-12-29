namespace Janus.Budget.Contracts;

/// <summary>
/// Ценная бумага Московской биржи с последней известной ценой.
/// </summary>
/// <param name="Id">Идентификатор бумаги.</param>
/// <param name="Code">Код на бирже. У облигаций он часто совпадает с ISIN.</param>
/// <param name="Name">Краткое название.</param>
/// <param name="Kind">Вид бумаги.</param>
/// <param name="Price">Цена одной бумаги в рублях, у облигации — вместе с накопленным купонным доходом. <see langword="null"/>, если цены нет.</param>
/// <param name="PricedAt">Время сделки, по которой известна цена, либо <see langword="null"/>, если цены нет.</param>
public sealed record SecurityDetails(
    Guid Id,
    [property: NotSensitive] string Code,
    [property: NotSensitive] string Name,
    SecurityKind Kind,
    [property: NotSensitive] decimal? Price = null,
    DateTimeOffset? PricedAt = null);
