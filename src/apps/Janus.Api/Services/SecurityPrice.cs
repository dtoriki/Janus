namespace Janus.Api.Services;

/*
 * Последняя цена одной бумаги в рублях вместе с накопленным купонным доходом.
 * Открытие, максимум и минимум того же дня его не содержат. Их нет, если они неизвестны.
 */
internal sealed record SecurityPrice(
    decimal Price,
    decimal? PreviousPrice,
    DateTimeOffset PricedAt,
    decimal AccruedInterest,
    decimal? Open = null,
    decimal? High = null,
    decimal? Low = null);
