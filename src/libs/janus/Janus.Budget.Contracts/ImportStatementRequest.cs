using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Выписка и выбор пользователя: куда и как загрузить её операции.
/// </summary>
public sealed record ImportStatementRequest
{
    /// <summary>
    /// Возвращает или инициализирует содержимое файла выписки.
    /// </summary>
    [Required]
    [MaxLength(BudgetLimits.STATEMENT_MAX_SIZE)]
    public byte[] File { get; init; } = [];

    /// <summary>
    /// Возвращает или инициализирует сегодняшний день пользователя. На него указаны остатки счетов.
    /// </summary>
    public DateOnly Today { get; init; }

    /// <summary>
    /// Возвращает или инициализирует признак того, что операциям без своей категории нужна категория из выписки.
    /// Если такой категории у пользователя нет, она создаётся.
    /// </summary>
    public bool UseBankCategories { get; init; }

    /// <summary>
    /// Возвращает или инициализирует счета выписки, операции которых нужно загрузить.
    /// </summary>
    [Required]
    [MinLength(1)]
    public ImportAccountRequest[] Accounts { get; init; } = [];
}
