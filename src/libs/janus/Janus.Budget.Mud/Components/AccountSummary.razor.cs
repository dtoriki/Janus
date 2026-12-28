using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Итоги счёта за период: остатки в начале и в конце, доходы, расходы и переводы.
/// </summary>
/// <remarks>
/// Переводы показаны, только если они были.
/// </remarks>
public partial class AccountSummary : LocalizedComponentBase<BudgetMudTexts>
{
    /// <summary>
    /// Возвращает или задаёт движение денег по счёту за период.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public AccountReport Report { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт признак кредитного счёта: его отрицательный остаток выводится как долг.
    /// </summary>
    [Parameter]
    public bool IsCredit { get; set; }

    /// <summary>
    /// Возвращает или задаёт период отчёта.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public BudgetPeriod Period { get; set; } = BudgetPeriod.CurrentMonth;

    /// <summary>
    /// Возвращает или задаёт обработчик выбора периода.
    /// </summary>
    [Parameter]
    public EventCallback<BudgetPeriod> PeriodChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountSummary"/>.
    /// </summary>
    public AccountSummary()
    {
    }

    private IEnumerable<(string Key, string Sum)> GetSums()
    {
        yield return (BudgetMudTexts.PERIOD_OPENING, BudgetLabels.GetBalance(Localizer, Report.OpeningBalance, IsCredit));

        yield return (BudgetMudTexts.MONEY_IN, MoneyText.FormatChange(Report.Income.Sum(total => total.Amount)));

        yield return (BudgetMudTexts.MONEY_OUT, MoneyText.FormatChange(-Report.Expenses.Sum(total => total.Amount)));

        if (Report.TransfersIn != 0)
        {
            yield return (BudgetMudTexts.TRANSFERS_IN, MoneyText.FormatChange(Report.TransfersIn));
        }

        if (Report.TransfersOut != 0)
        {
            yield return (BudgetMudTexts.TRANSFERS_OUT, MoneyText.FormatChange(-Report.TransfersOut));
        }

        yield return (BudgetMudTexts.PERIOD_CLOSING, BudgetLabels.GetBalance(Localizer, Report.ClosingBalance, IsCredit));
    }
}
