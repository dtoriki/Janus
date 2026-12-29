namespace Janus.Budget.Contracts;

/// <summary>
/// Сумма операций одной категории.
/// </summary>
/// <param name="Category">Название категории либо <see langword="null"/> для операций без категории.</param>
/// <param name="Amount">Сумма в рублях.</param>
public sealed record CategoryTotal([property: NotSensitive] string? Category, decimal Amount);
