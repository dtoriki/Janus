namespace Janus.Api.Services;

// Прибыль от продажи: выручка за вычетом комиссии и того, во что обошлись проданные бумаги. У убыточной продажи она меньше нуля.
internal readonly record struct SaleResult(Guid TradeId, Guid AccountId, DateOnly Date, decimal Profit);
