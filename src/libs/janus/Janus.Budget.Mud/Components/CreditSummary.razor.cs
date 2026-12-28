using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Условия кредитного счёта: лимит, сколько ещё можно потратить, беспроцентный период и его последний день.
/// </summary>
public partial class CreditSummary : LocalizedComponentBase<BudgetMudTexts>
{
    private string EndText
    {
        get
        {
            if (Account.Balance >= 0)
            {
                return Localizer[BudgetMudTexts.NO_CREDIT_DEBT];
            }

            return Account.GraceEndsOn is null
                ? Localizer[BudgetMudTexts.NOT_SET]
                : BudgetLabels.GetDate(Localizer, Account.GraceEndsOn.Value, Today);
        }
    }

    /// <summary>
    /// Возвращает или задаёт кредитный счёт с остатком на сегодняшний день.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public CreditAccountDetails Account { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditSummary"/>.
    /// </summary>
    public CreditSummary()
    {
    }
}
