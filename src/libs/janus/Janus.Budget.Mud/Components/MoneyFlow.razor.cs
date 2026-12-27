using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Вид «Поток»: доходы периода стекаются к кругу с остатком, расходы выходят из него.
/// </summary>
/// <remarks>
/// С каждой стороны показано не больше шести линий, самые мелкие сложены в одну линию.
/// </remarks>
public partial class MoneyFlow : LocalizedComponentBase<BudgetMudTexts>
{
    // Записи с массивами равны, только если равны ссылки, поэтому данные создаются один раз на отчёт и признак группировки.
    private sealed record FlowDrawing(decimal[] Ins, decimal[] Outs, double Scale);

    private const double SCALE = 1.3;
    private const double DAY_SCALE = .5;
    private const int LONG_TEXT = 11;

    private FlowLane[] _income = [];
    private FlowLane[] _expenses = [];
    private FlowDrawing _drawing = new([], [], SCALE);
    private FlowReport? _shownReport;
    private FlowGrouping _shownGrouping;

    private decimal IncomeTotal => _income.Sum(lane => lane.Amount);

    private decimal ExpenseTotal => _expenses.Sum(lane => lane.Amount);

    private string BalanceTitle
    {
        get
        {
            DateOnly to = Period.GetRange(Today).To;

            return to == Today
                ? Localizer[BudgetMudTexts.BALANCE_NOW]
                : Localizer[BudgetMudTexts.BALANCE_ON, BudgetLabels.GetDate(Localizer, to, Today)];
        }
    }

    /// <summary>
    /// Возвращает или задаёт движение денег за период.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public FlowReport Report { get; set; } = default!;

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
    /// Возвращает или задаёт признак, по которому сложены доходы и расходы.
    /// </summary>
    [Parameter]
    public FlowGrouping Grouping { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора признака.
    /// </summary>
    [Parameter]
    public EventCallback<FlowGrouping> GroupingChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт справочник MCC, чьи названия подписывают линии.
    /// </summary>
    [Parameter]
    public IReadOnlyList<MccDetails> Mccs { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="MoneyFlow"/>.
    /// </summary>
    public MoneyFlow()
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
        (_income, _expenses) = Grouping switch
        {
            FlowGrouping.Mcc => (FlowLanes.Create(Report.IncomeByMcc), FlowLanes.Create(Report.ExpensesByMcc)),
            FlowGrouping.Title => (FlowLanes.Create(Report.IncomeByTitle), FlowLanes.Create(Report.ExpensesByTitle)),
            _ => (FlowLanes.Create(Report.Income), FlowLanes.Create(Report.Expenses)),
        };
        _drawing = new FlowDrawing(
            _income.Select(lane => lane.Amount).ToArray(),
            _expenses.Select(lane => lane.Amount).ToArray(),
            Period.Kind == BudgetPeriodKind.Day ? DAY_SCALE : SCALE);
    }
}
