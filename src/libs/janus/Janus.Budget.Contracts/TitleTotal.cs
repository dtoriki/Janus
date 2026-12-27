namespace Janus.Budget.Contracts;

/// <summary>
/// Сумма операций с одним названием.
/// </summary>
/// <param name="Title">Название операции либо <see langword="null"/> для операций без названия.</param>
/// <param name="Amount">Сумма в рублях.</param>
public sealed record TitleTotal(string? Title, decimal Amount);
