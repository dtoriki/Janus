using System.ComponentModel.DataAnnotations;

namespace Janus.Budget.Contracts;

/// <summary>
/// Данные нового или изменяемого кредитного счёта.
/// </summary>
public sealed record SaveCreditAccountRequest : SaveAccountRequest
{
    /// <summary>
    /// Возвращает или инициализирует кредитный лимит в рублях.
    /// </summary>
    public decimal Limit { get; init; }

    /// <summary>
    /// Возвращает или инициализирует длину беспроцентного периода в днях либо <see langword="null"/>, если она неизвестна.
    /// </summary>
    [Range(1, BudgetLimits.GRACE_MAX_DAYS)]
    public int? GraceDays { get; init; }

    /// <summary>
    /// Возвращает или инициализирует последний день беспроцентного периода, который назвал банк,
    /// либо <see langword="null"/>, если день нужно вычислить. Указанный день действует, пока нынешний долг не погашен.
    /// </summary>
    public DateOnly? GraceEndsOn { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сегодняшний день пользователя. Обязателен вместе с <see cref="GraceEndsOn"/>.
    /// </summary>
    public DateOnly Today { get; init; }
}
