using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Итоги счёта за период: остатки в начале и в конце, доходы, расходы, переводы и сделки с бумагами.
/// </summary>
/// <remarks>
/// Переводы и сделки показаны, только если они были.
/// </remarks>
public partial class AccountSummary : LocalizedComponentBase<BudgetMudTexts>
{
    private decimal Income => Report.Income.Sum(total => total.Amount) + Report.SaleProfit;

    private decimal Expenses => Report.Expenses.Sum(total => total.Amount) + Report.SaleLoss;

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
    /// Возвращает или задаёт признак счёта с бумагами. Остатки такого счёта подписаны как свободные деньги.
    /// </summary>
    [Parameter]
    public bool HasSecurities { get; set; }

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
        yield return (HasSecurities ? BudgetMudTexts.PERIOD_OPENING_FREE : BudgetMudTexts.PERIOD_OPENING, BudgetLabels.GetBalance(Localizer, Report.OpeningBalance, IsCredit));

        yield return (BudgetMudTexts.MONEY_IN, MoneyText.FormatChange(Income));

        yield return (BudgetMudTexts.MONEY_OUT, MoneyText.FormatChange(-Expenses));

        if (Report.TransfersIn != 0)
        {
            yield return (BudgetMudTexts.TRANSFERS_IN, MoneyText.FormatChange(Report.TransfersIn));
        }

        if (Report.TransfersOut != 0)
        {
            yield return (BudgetMudTexts.TRANSFERS_OUT, MoneyText.FormatChange(-Report.TransfersOut));
        }

        // Остальное изменение остатка дали сделки с бумагами. Прибыль от них уже вошла в доходы, а убыток — в расходы.
        decimal trades = Report.ClosingBalance - Report.OpeningBalance - Income + Expenses - Report.TransfersIn + Report.TransfersOut;

        if (trades != 0)
        {
            yield return (BudgetMudTexts.TRADES_SUM, MoneyText.FormatChange(trades));
        }

        yield return (HasSecurities ? BudgetMudTexts.PERIOD_CLOSING_FREE : BudgetMudTexts.PERIOD_CLOSING, BudgetLabels.GetBalance(Localizer, Report.ClosingBalance, IsCredit));
    }
}
