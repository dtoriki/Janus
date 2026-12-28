namespace Janus.Budget.Contracts;

/// <summary>
/// Остаток на одном счёте или общий остаток в конце дня.
/// </summary>
/// <param name="Date">День.</param>
/// <param name="Balance">Остаток в рублях с учётом плановых платежей по этот день.</param>
public sealed record DailyBalance(DateOnly Date, decimal Balance);
