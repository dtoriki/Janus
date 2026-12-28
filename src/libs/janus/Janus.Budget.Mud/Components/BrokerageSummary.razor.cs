using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Стоимость брокерского счёта: свободные деньги, бумаги, прибыль с комиссией и без неё, изменение за день и время цен.
/// </summary>
public partial class BrokerageSummary : LocalizedComponentBase<BudgetMudTexts>
{
    private decimal Profit => Account.SecuritiesValue - Account.SecuritiesCost;

    /// <summary>
    /// Возвращает или задаёт брокерский счёт со стоимостью на сегодняшний день.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public BrokerageAccountDetails Account { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageSummary"/>.
    /// </summary>
    public BrokerageSummary()
    {
    }
}