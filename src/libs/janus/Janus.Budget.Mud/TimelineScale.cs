using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Вертикальная шкала графика. Границы и деления — круглые числа.
 */
internal sealed record TimelineScale(decimal Min, decimal Max, IReadOnlyList<decimal> Ticks)
{
    private const decimal EMPTY_MAX = 1000m;
    private const decimal MIN_POWER = .00000001m;
    private static readonly decimal[] _stepFactors = [1m, 2m, 2.5m, 5m, 10m];

    // Шкала остатков. Ноль на ней есть всегда: важно, не уходят ли деньги в минус.
    public static TimelineScale Create(IReadOnlyList<DailyBalance> balances)
    {
        return Create(Math.Min(0m, balances.Min(balance => balance.Balance)), Math.Max(0m, balances.Max(balance => balance.Balance)));
    }

    // Шкала стоимости. Она начинается не с нуля: иначе изменения дорогого счёта слились бы в прямую.
    public static TimelineScale Create(IReadOnlyList<AccountValue> values)
    {
        return Create(values.Min(value => value.Total), values.Max(value => value.Total));
    }

    // Шкала цены. Деления бывают и дробными: дешёвая бумага меняется на доли копейки.
    public static TimelineScale CreatePrecise(decimal lowest, decimal highest)
    {
        decimal margin = highest > lowest ? 0m : Math.Max(Math.Abs(lowest) / 100, MIN_POWER);

        return Create(lowest - margin, highest + margin, MIN_POWER);
    }

    // Доля высоты от верха шкалы: 0 — наибольшее значение, 1 — наименьшее.
    public decimal GetOffset(decimal value)
    {
        return (Max - value) / (Max - Min);
    }

    private static TimelineScale Create(decimal lowest, decimal highest, decimal minPower = 1m)
    {
        decimal step = GetStep(highest > lowest ? highest - lowest : EMPTY_MAX, minPower);
        decimal min = Math.Floor(lowest / step) * step;
        decimal max = highest > lowest ? Math.Ceiling(highest / step) * step : min + EMPTY_MAX;
        decimal[] ticks = Enumerable.Range(0, (int)((max - min) / step) + 1)
            .Select(index => min + (index * step))
            .ToArray();

        return new TimelineScale(min, max, ticks);
    }

    // Делений получается от двух до четырёх: больше не нужно, точные суммы есть в подсказке и списках.
    private static decimal GetStep(decimal range, decimal minPower)
    {
        decimal rough = range / 2;
        decimal power = 1m;
        while (power * 10 <= rough)
        {
            power *= 10;
        }

        while (power > rough && power > minPower)
        {
            power /= 10;
        }

        return _stepFactors.Select(factor => factor * power).First(step => step >= rough);
    }
}
