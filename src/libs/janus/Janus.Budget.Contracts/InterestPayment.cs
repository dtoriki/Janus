namespace Janus.Budget.Contracts;

/// <summary>
/// Выплата процентов по накопительному счёту.
/// </summary>
/// <param name="Month">Первый день месяца, за который начислены проценты.</param>
/// <param name="PaidOn">День выплаты.</param>
/// <param name="Amount">Сумма в рублях.</param>
/// <param name="Rate">Итоговая ставка в процентах годовых либо <see langword="null"/>, если банк её не назвал.</param>
public sealed record InterestPayment(
    DateOnly Month,
    DateOnly PaidOn,
    decimal Amount,
    [property: NotSensitive] decimal? Rate);
