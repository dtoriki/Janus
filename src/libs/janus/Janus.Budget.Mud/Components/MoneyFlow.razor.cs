using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Вид «Поток»: доходы периода стекаются к кругу с остатком, расходы выходят из него. Деньги с кредитных счетов и их погашение — линии другого цвета.
/// </summary>
/// <remarks>
/// С каждой стороны показано не больше шести линий, самые мелкие сложены в одну линию. Линии кредитных денег в суммы доходов и расходов не входят.
/// </remarks>
public partial class MoneyFlow : LocalizedComponentBase<BudgetMudTexts>
{
    // Записи с массивами равны, только если равны ссылки, поэтому данные создаются один раз на отчёт и признак группировки.
    private sealed record FlowDrawing(FlowBand[] Ins, FlowBand[] Outs, double Scale);

    // Вид счёта задаёт цвет. null — цвет стороны.
    private sealed record FlowBand(decimal Amount, string? Kind);

    private const double SCALE = 1.3;
    private const double DAY_SCALE = .5;
    private const int LONG_TEXT = 11;

    private FlowLane[] _income = [];
    private FlowLane[] _expenses = [];
    private FlowLane[] _incomeKinds = [];
    private FlowLane[] _expenseKinds = [];
    private FlowDrawing _drawing = new([], [], SCALE);
    private FlowReport? _shownReport;
    private FlowGrouping _shownGrouping;

    private decimal IncomeTotal => _income.Sum(lane => lane.Amount);

    private decimal ExpenseTotal => _expenses.Sum(lane => lane.Amount);

    private decimal Change => Report.ClosingBalance - Report.OpeningBalance;

    // Часть изменения, которую дали не операции, а бумаги: их цены, продажи, комиссии и бумаги, добавленные без оплаты.
    private decimal SecuritiesChange => Change + Report.SaleProfit - Report.SaleLoss
        - (IncomeTotal - ExpenseTotal + Report.AccountKinds.Where(flow => !flow.IsOwnMoney).Sum(flow => flow.In - flow.Out));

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
    /// Возвращает или задаёт сегодняшний долг по кредитным счетам, без знака минус. Показан, если период заканчивается сегодня.
    /// </summary>
    [Parameter]
    public decimal CreditDebt { get; set; }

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
        _incomeKinds = FlowLanes.Create(Report.AccountKinds, isIncoming: true);
        _expenseKinds = FlowLanes.Create(Report.AccountKinds, isIncoming: false);
        int incomeCount = FlowLanes.MAX_COUNT - _incomeKinds.Length;
        int expenseCount = FlowLanes.MAX_COUNT - _expenseKinds.Length;
        FlowLane[] profit = FlowLanes.CreateSales(Report.SaleProfit, isIncome: true);
        FlowLane[] loss = FlowLanes.CreateSales(Report.SaleLoss, isIncome: false);
        (_income, _expenses) = Grouping switch
        {
            FlowGrouping.Mcc => (FlowLanes.Create(Report.IncomeByMcc, incomeCount, profit), FlowLanes.Create(Report.ExpensesByMcc, expenseCount, loss)),
            FlowGrouping.Title => (FlowLanes.Create(Report.IncomeByTitle, incomeCount, profit), FlowLanes.Create(Report.ExpensesByTitle, expenseCount, loss)),
            _ => (FlowLanes.Create(Report.Income, incomeCount, profit), FlowLanes.Create(Report.Expenses, expenseCount, loss)),
        };
        _drawing = new FlowDrawing(
            CreateBands([.. _income, .. _incomeKinds]),
            CreateBands([.. _expenses, .. _expenseKinds]),
            Period.Kind == BudgetPeriodKind.Day ? DAY_SCALE : SCALE);
    }

    private static FlowBand[] CreateBands(FlowLane[] lanes)
    {
        return lanes.Select(lane => new FlowBand(lane.Amount, lane.AccountKind)).ToArray();
    }
}
