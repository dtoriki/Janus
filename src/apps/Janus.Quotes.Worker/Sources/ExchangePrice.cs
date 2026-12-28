using Janus.Budget.Contracts;

namespace Janus.Quotes.Worker.Sources;

/*
 * Цена так, как её сообщает биржа. У облигации это процент от номинала, а номинал бывает в другой валюте.
 * Открытия, максимума и минимума нет, если сегодня бумагой ещё не торговали.
 * Накопленный купонный доход биржа всегда сообщает в рублях, если бумага торгуется за рубли.
 */
internal sealed record ExchangePrice(
    string Code,
    SecurityKind Kind,
    decimal Price,
    decimal? PreviousPrice,
    decimal AccruedInterest,
    decimal FaceValue,
    string FaceCurrency,
    DateTimeOffset PricedAt,
    decimal? Open,
    decimal? High,
    decimal? Low);
