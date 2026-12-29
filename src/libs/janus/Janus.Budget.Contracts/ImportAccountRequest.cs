using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт из выписки и счёт пользователя, которому он соответствует. На него попадут операции этого счёта и переводы с его номером.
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

    /// <summary>
    /// Возвращает или инициализирует вид счёта и данные этого вида. <see langword="null"/> оставляет вид прежним, новый счёт — обычным.
    /// Название и остаток из этих данных не используются: их задают <see cref="Name"/> и <see cref="Balance"/>, а договоры — <see cref="ContractNumbers"/>.
    /// </summary>
    public SaveAccountRequest? Settings { get; init; }

    /// <summary>
    /// Возвращает или инициализирует номера договоров, по которым импорт узнаёт счёт. Они действуют уже для этой выписки и заменяют прежние,
    /// а <see langword="null"/> оставляет прежние без изменений.
    /// </summary>
    [MaxLength(BudgetLimits.ACCOUNT_CONTRACTS_MAX_COUNT)]
    public IReadOnlyList<string>? ContractNumbers { get; init; }
}
