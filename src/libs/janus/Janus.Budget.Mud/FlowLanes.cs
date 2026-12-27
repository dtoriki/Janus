using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

// Линия рисунка: одна группа операций либо сумма мелких групп, для которых места не хватило. Ключ — название категории, MCC или название операции.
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
