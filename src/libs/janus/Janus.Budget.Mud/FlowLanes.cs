using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

// Линия рисунка или строка списка: одна группа операций либо сумма мелких групп, для которых места не хватило. Ключ — название категории, MCC или название операции.
// У денег со счетов особого вида ключа нет, а вид указан.
internal sealed record FlowLane(string? Key, decimal Amount, bool IsRest = false, string? AccountKind = null);

/*
 * Группы, которые помещаются на рисунке. Мелкие складываются в одну линию, и она всегда последняя.
 */
internal static class FlowLanes
{
    public const int MAX_COUNT = 6;

    public static FlowLane[] Create(IReadOnlyList<CategoryTotal> totals, int maxCount = MAX_COUNT)
    {
        return Create(totals.Select(total => new FlowLane(total.Category, total.Amount)), maxCount);
    }

    public static FlowLane[] Create(IReadOnlyList<MccTotal> totals, int maxCount = MAX_COUNT)
    {
        return Create(totals.Select(total => new FlowLane(total.Mcc, total.Amount)), maxCount);
    }

    public static FlowLane[] Create(IReadOnlyList<TitleTotal> totals, int maxCount = MAX_COUNT)
    {
        return Create(totals.Select(total => new FlowLane(total.Title, total.Amount)), maxCount);
    }

    // Деньги со счетов, где они не свои: у каждого вида счёта своя линия и свой цвет.
    public static FlowLane[] Create(IReadOnlyList<AccountKindFlow> flows, bool isIncoming)
    {
        return flows
            .Select(flow => new FlowLane(null, isIncoming ? flow.In : flow.Out, AccountKind: flow.Kind))
            .Where(lane => lane.Amount > 0)
            .ToArray();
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

    private static FlowLane[] Create(IEnumerable<FlowLane> lanes, int maxCount)
    {
        FlowLane[] ordered = lanes.OrderByDescending(lane => lane.Amount).ToArray();

        if (ordered.Length <= maxCount)
        {
            return ordered;
        }

        FlowLane rest = new(null, ordered.Skip(maxCount - 1).Sum(lane => lane.Amount), IsRest: true);

        return [.. ordered.Take(maxCount - 1), rest];
    }
}
