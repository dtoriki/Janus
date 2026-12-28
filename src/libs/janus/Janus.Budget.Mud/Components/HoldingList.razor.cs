using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Бумаги брокерского счёта по видам. Внутри вида первой стоит самая дорогая.
/// </summary>
public partial class HoldingList : LocalizedComponentBase<BudgetMudTexts>
{
    /// <summary>
    /// Возвращает или задаёт бумаги счёта.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<HoldingDetails> Holdings { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на бумагу.
    /// </summary>
    [Parameter]
    public EventCallback<HoldingDetails> OnSelect { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="HoldingList"/>.
    /// </summary>
    public HoldingList()
    {
    }
}