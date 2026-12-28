namespace Janus.Quotes.Worker.Updates;

// Дни, за которые бумаге нужны цены закрытия. IsNew — появилась новая бумага или более ранняя сделка, и ждать следующей проверки не нужно.
internal sealed record PriceHistoryGap(Guid SecurityId, DateOnly From, DateOnly Till, bool IsNew);
