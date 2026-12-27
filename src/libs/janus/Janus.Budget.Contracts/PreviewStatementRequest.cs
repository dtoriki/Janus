using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Выписка, содержание которой нужно показать до загрузки.
/// </summary>
public sealed record PreviewStatementRequest
{
    /// <summary>
    /// Возвращает или инициализирует содержимое файла выписки.
    /// </summary>
    [Required]
    [MaxLength(BudgetLimits.STATEMENT_MAX_SIZE)]
    public byte[] File { get; init; } = [];
}
