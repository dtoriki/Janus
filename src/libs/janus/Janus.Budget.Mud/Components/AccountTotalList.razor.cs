using System.Globalization;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Доходы или расходы счёта по категориям, MCC или названиям операций. Полоса под строкой показывает сумму относительно наибольшей.
/// </summary>
/// <remarks>
/// Сначала показаны шесть строк, остальные открываются частями.
/// </remarks>
public partial class AccountTotalList : LocalizedComponentBase<BudgetMudTexts>
{
    private const int FIRST_COUNT = 6;
    private const int PAGE_SIZE = 20;

    private FlowLane[] _lanes = [];
    private int _visibleCount = FIRST_COUNT;
    private AccountReport? _shownReport;
    private FlowGrouping _shownGrouping;

    /// <summary>
    /// Возвращает или задаёт движение денег по счёту за период.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public AccountReport Report { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт признак, по которому сложены операции.
    /// </summary>
    [Parameter]
    public FlowGrouping Grouping { get; set; }

    /// <summary>
    /// Возвращает или задаёт справочник MCC, чьи названия подписывают строки.
    /// </summary>
    [Parameter]
    public IReadOnlyList<MccDetails> Mccs { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт признак доходов. По умолчанию показаны расходы.
    /// </summary>
    [Parameter]
    public bool IsIncome { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountTotalList"/>.
    /// </summary>
    public AccountTotalList()
    {
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_shownReport, Report) && _shownGrouping == Grouping)
        {
            return;
        }

        _shownReport = Report;
        _shownGrouping = Grouping;
        _lanes = FlowLanes.CreateAll(Report, Grouping, IsIncome);
        _visibleCount = FIRST_COUNT;
    }

    private string GetWidth(FlowLane lane)
    {
        return string.Create(CultureInfo.InvariantCulture, $"width:{lane.Amount / _lanes[0].Amount * 100:0.#}%");
    }
}
