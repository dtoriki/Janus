namespace Janus.Budget.Contracts;

/// <summary>
/// Сумма операций с одним названием.
/// </summary>
/// <param name="Title">Название операции либо <see langword="null"/> для операций без названия.</param>
/// <param name="Amount">Сумма в рублях.</param>
/// <param name="HasMcc">Признак того, что MCC есть у всех этих операций: их название — торговая точка.</param>
public sealed record TitleTotal(
    [property: Sensitive(VisibleWith = nameof(TitleTotal.HasMcc))] string? Title,
    decimal Amount,
    bool HasMcc = false);
