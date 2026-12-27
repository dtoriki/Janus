using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт выписки и счёт пользователя, на который попадут его операции.
/// </summary>
public sealed record ImportAccountRequest
{
    /// <summary>
    /// Возвращает или инициализирует номер счёта в выписке.
    /// </summary>
    [Required]
    public string Number { get; init; } = string.Empty;

    /// <summary>
    /// Возвращает или инициализирует идентификатор счёта пользователя либо <see langword="null"/>, если нужен новый счёт.
    /// </summary>
    public Guid? AccountId { get; init; }

    /// <summary>
    /// Возвращает или инициализирует название нового счёта.
    /// </summary>
    [StringLength(BudgetLimits.ACCOUNT_NAME_MAX_LENGTH)]
    public string? Name { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сегодняшний остаток в рублях. По нему вычисляется начальный остаток.
    /// <see langword="null"/> оставляет начальный остаток прежним, у нового счёта — нулевым.
    /// </summary>
    public decimal? Balance { get; init; }
}
