using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Проценты накопительного счёта: ставка, ожидаемая и последняя выплаты и сумма всех выплат.
/// </summary>
public partial class SavingsSummary : BudgetComponentBase
{
    private string? RateNote
    {
        get
        {
            if (Account.RateLimit is not null && Account.BaseRate is not null)
            {
                return Localizer[BudgetMudTexts.RATE_LIMIT_NOTE, MoneyText.Format(Account.RateLimit.Value), BudgetLabels.FormatRate(Account.BaseRate.Value)];
            }

            if (Account.Rate is not null)
            {
                return Localizer[BudgetMudTexts.RATE_OWN_NOTE];
            }

            return Account.LastPayment?.Rate is null ? null : Localizer[BudgetMudTexts.RATE_MONTH_NOTE, BudgetLabels.GetMonth(Account.LastPayment.Month)].Value;
        }
    }

    // Проценты не ожидаются, если ставка неизвестна или за этот месяц они уже выплачены.
    private string ExpectedText
    {
        get
        {
            if (Account.ExpectedInterest is not null)
            {
                return Localizer[BudgetMudTexts.APPROXIMATELY, MoneyText.Format(Account.ExpectedInterest.Value)];
            }

            return Localizer[Account.CurrentRate is null ? BudgetMudTexts.RATE_UNKNOWN : BudgetMudTexts.INTEREST_PAID];
        }
    }

    /// <summary>
    /// Возвращает или задаёт накопительный счёт с остатком на сегодняшний день.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public SavingsAccountDetails Account { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsSummary"/>.
    /// </summary>
    public SavingsSummary()
    {
    }
}
