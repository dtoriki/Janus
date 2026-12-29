namespace Janus.Budget.Contracts;

/// <summary>
/// Деньги, которые за период пришли со счетов одного вида и ушли на них. Это не доход и не расход.
/// </summary>
/// <param name="Kind">Имя вида счёта из <see cref="AccountKinds"/>.</param>
/// <param name="In">Сколько денег пришло, в рублях. У кредитных счетов это покупки в кредит и переводы с них, у брокерских и у счетов, от которых известен только номер, — переводы с них.</param>
/// <param name="Out">Сколько денег ушло, в рублях. У кредитных счетов это погашение, у брокерских и у счетов, от которых известен только номер, — переводы на них.</param>
/// <param name="IsOwnMoney">Признак того, что счета этого вида входят в общий остаток и такое движение его не меняет.</param>
public sealed record AccountKindFlow([property: NotSensitive] string Kind, decimal In, decimal Out, bool IsOwnMoney = false);
