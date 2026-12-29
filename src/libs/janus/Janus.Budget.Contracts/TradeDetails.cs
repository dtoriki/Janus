namespace Janus.Budget.Contracts;

/// <summary>
/// Сделка с ценной бумагой на брокерском счёте.
/// </summary>
/// <param name="Id">Идентификатор сделки.</param>
/// <param name="Kind">Вид сделки.</param>
/// <param name="Date">День сделки.</param>
/// <param name="Security">Бумага. Цена в ней не заполнена.</param>
/// <param name="Quantity">Число бумаг.</param>
/// <param name="Amount">Сумма сделки в рублях без комиссии, у облигации — вместе с накопленным купонным доходом.</param>
/// <param name="Fee">Комиссия в рублях.</param>
/// <param name="AffectsMoney">Признак того, что сделка изменила деньги на счёте.</param>
/// <param name="Profit">Прибыль от продажи с учётом комиссий, в рублях. У убыточной продажи она меньше нуля, у покупки — <see langword="null"/>.</param>
public sealed record TradeDetails(
    Guid Id,
    TradeKind Kind,
    DateOnly Date,
    SecurityDetails Security,
    [property: Sensitive] int Quantity,
    decimal Amount,
    decimal Fee,
    bool AffectsMoney,
    decimal? Profit = null);
