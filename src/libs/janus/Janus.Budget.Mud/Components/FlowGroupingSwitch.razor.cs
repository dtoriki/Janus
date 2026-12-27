using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Переключатель признака группировки: по категориям, по MCC или по названию операции.
/// </summary>
public partial class FlowGroupingSwitch : LocalizedComponentBase<BudgetMudTexts>
{
    private static readonly (FlowGrouping Grouping, string Key)[] _groupings =
    [
        (FlowGrouping.Category, BudgetMudTexts.GROUPING_CATEGORY),
        (FlowGrouping.Mcc, BudgetMudTexts.GROUPING_MCC),
        (FlowGrouping.Title, BudgetMudTexts.GROUPING_TITLE),
    ];

    /// <summary>
    /// Возвращает или задаёт выбранный признак.
    /// </summary>
    [Parameter]
    public FlowGrouping Value { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора признака.
    /// </summary>
    [Parameter]
    public EventCallback<FlowGrouping> ValueChanged { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="FlowGroupingSwitch"/>.
    /// </summary>
    public FlowGroupingSwitch()
    {
    }
}
