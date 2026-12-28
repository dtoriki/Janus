namespace Janus.Quotes.Worker.Sources;

// Цены одного торгового дня в том виде, в котором их сообщает биржа. Price — цена закрытия.
internal sealed record ClosePrice(
    DateOnly Date,
    string Board,
    decimal Price,
    decimal Open,
    decimal High,
    decimal Low,
    decimal AccruedInterest,
    decimal FaceValue,
    string FaceCurrency);
