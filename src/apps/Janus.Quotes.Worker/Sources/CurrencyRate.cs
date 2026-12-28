namespace Janus.Quotes.Worker.Sources;

// Курс одной валюты: сколько рублей стоит её единица. По Id курсы этой валюты запрашиваются за период.
internal sealed record CurrencyRate(string Id, string Currency, decimal Rate);
