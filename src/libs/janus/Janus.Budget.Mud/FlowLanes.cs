using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

// Линия рисунка или строка списка: одна группа операций либо сумма мелких групп, для которых места не хватило. Ключ — название категории, MCC или название операции.
internal sealed record FlowLane(string? Key, decimal Amount, bool IsRest = false);

/*
 * Группы, которые помещаются на рисунке. Мелкие складываются в одну линию, и она всегда последняя.
 */
internal static class FlowLanes
{
    public const int MAX_COUNT = 6;

    public static FlowLane[] Create(IReadOnlyList<CategoryTotal> totals)
    {
        return Create(totals.Select(total => new FlowLane(total.Category, total.Amount)));
    }

    public static FlowLane[] Create(IReadOnlyList<MccTotal> totals)
    {
        return Create(totals.Select(total => new FlowLane(total.Mcc, total.Amount)));
    }

    public static FlowLane[] Create(IReadOnlyList<TitleTotal> totals)
    {
        return Create(totals.Select(total => new FlowLane(total.Title, total.Amount)));
    }

    // Все группы счёта без сложения мелких: в списке, в отличие от рисунка, места хватает.
    public static FlowLane[] CreateAll(AccountReport report, FlowGrouping grouping, bool isIncome)
    {
        IEnumerable<FlowLane> lanes = grouping switch
        {
            FlowGrouping.Mcc => (isIncome ? report.IncomeByMcc : report.ExpensesByMcc).Select(total => new FlowLane(total.Mcc, total.Amount)),
            FlowGrouping.Title => (isIncome ? report.IncomeByTitle : report.ExpensesByTitle).Select(total => new FlowLane(total.Title, total.Amount)),
            _ => (isIncome ? report.Income : report.Expenses).Select(total => new FlowLane(total.Category, total.Amount)),
        };

        return lanes.OrderByDescending(lane => lane.Amount).ToArray();
    }

    private static FlowLane[] Create(IEnumerable<FlowLane> lanes)
    {
        FlowLane[] ordered = lanes.OrderByDescending(lane => lane.Amount).ToArray();

        if (ordered.Length <= MAX_COUNT)
        {
            return ordered;
        }

        FlowLane rest = new(null, ordered.Skip(MAX_COUNT - 1).Sum(lane => lane.Amount), IsRest: true);

        return [.. ordered.Take(MAX_COUNT - 1), rest];
    }
}
