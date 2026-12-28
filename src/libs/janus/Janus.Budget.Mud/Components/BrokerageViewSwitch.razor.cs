using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Переключатель графика брокерского счёта: стоимость или свечи.
/// </summary>
public partial class BrokerageViewSwitch : LocalizedComponentBase<BudgetMudTexts>
{
    private static readonly (BrokerageView View, string Key)[] _views =
    [
        (BrokerageView.Value, BudgetMudTexts.VIEW_VALUE),
        (BrokerageView.Candles, BudgetMudTexts.VIEW_CANDLES),
    ];

    /// <summary>
    /// Возвращает или задаёт выбранный график.
    /// </summary>
    [Parameter]
    public BrokerageView Value { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора графика.
    /// </summary>
    [Parameter]
    public EventCallback<BrokerageView> ValueChanged { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageViewSwitch"/>.
    /// </summary>
    public BrokerageViewSwitch()
    {
    }
}
