using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Поля кредитного счёта: лимит, беспроцентный период и, если есть долг, последний день без процентов.
/// </summary>
/// <remarks>
/// Последний день необязателен: без него он вычисляется по операциям. Подсказка под полем показывает вычисленный день.
/// </remarks>
public partial class CreditFields : LocalizedComponentBase<BudgetMudTexts>
{
    private string? DaysError => IsChecked && Input.IsGraceDaysInvalid
        ? Localizer[BudgetMudTexts.GRACE_DAYS_ERROR, BudgetLimits.GRACE_MAX_DAYS].Value
        : null;

    /// <summary>
    /// Возвращает или задаёт введённые условия. Компонент изменяет этот же экземпляр.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public CreditAccountInput Input { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт обработчик, который вызывается после изменения условий.
    /// </summary>
    [Parameter]
    public EventCallback InputChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт остаток счёта: долг отрицателен. <see langword="null"/> — сумма ещё не введена.
    /// </summary>
    [Parameter]
    public decimal? Balance { get; set; }

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт день, в который появился долг, либо <see langword="null"/>, если он неизвестен.
    /// </summary>
    [Parameter]
    public DateOnly? DebtSince { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что долг появился до первой операции и вычислить последний день нельзя.
    /// </summary>
    [Parameter]
    public bool IsDebtOlderThanOperations { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что ошибки ввода пора показать.
    /// </summary>
    [Parameter]
    public bool IsChecked { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditFields"/>.
    /// </summary>
    public CreditFields()
    {
    }

    private Task NotifyAsync()
    {
        return InputChanged.InvokeAsync();
    }

    private string GetEndHint()
    {
        if (IsDebtOlderThanOperations)
        {
            return Localizer[BudgetMudTexts.GRACE_END_UNKNOWN];
        }

        if (DebtSince is null || Input.GraceDays is null || Input.IsGraceDaysInvalid)
        {
            return Localizer[BudgetMudTexts.GRACE_END_EMPTY];
        }

        DateOnly end = GracePeriod.GetEnd(DebtSince.Value, Input.GraceDays.Value);

        return Localizer[BudgetMudTexts.GRACE_END_CALCULATED, BudgetLabels.GetDate(Localizer, end, Today)];
    }
}
