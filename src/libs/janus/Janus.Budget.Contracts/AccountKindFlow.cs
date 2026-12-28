namespace Janus.Budget.Contracts;

/// <summary>
/// Деньги, которые за период пришли со счетов одного вида и ушли на них. Это не доход и не расход.
/// </summary>
/// <param name="Kind">Имя вида счёта из <see cref="AccountKinds"/>.</param>
/// <param name="In">Сколько денег пришло, в рублях. У кредитных счетов это покупки в кредит и переводы с них.</param>
/// <param name="Out">Сколько денег ушло, в рублях. У кредитных счетов это погашение.</param>
public sealed record AccountKindFlow(string Kind, decimal In, decimal Out);
