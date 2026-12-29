using Janus.Budget.Contracts;

namespace Janus.Api.Services;

/*
 * Проценты накопительного счёта за месяц по правилам Альфа-Счёта. Считаются по остатку на начало каждого дня, то есть на конец прошлого.
 * Дни после последнего изменения входят с тем же остатком, поэтому для незаконченного месяца это ожидаемая сумма.
 */
internal static class SavingsInterest
{
    private const decimal PERCENT = 100m;

    // rate действует до rateLimit, а сверх него — baseRate. Изменения идут по возрастанию дней, по одному на день.
    public static decimal Calculate(
        InterestBasis basis,
        decimal openingBalance,
        IReadOnlyList<BalanceChange> changes,
        DateOnly month,
        decimal rate,
        decimal? rateLimit,
        decimal? baseRate)
    {
        ArgumentNullException.ThrowIfNull(changes);

        DateOnly from = new(month.Year, month.Month, 1);
        decimal[] balances = GetMorningBalances(openingBalance, changes, from);
        int daysInYear = DateTime.IsLeapYear(from.Year) ? 366 : 365;

        if (basis == InterestBasis.DailyBalance)
        {
            return Round(balances.Sum(GetYearInterest) / daysInYear);
        }

        // У нового счёта и у счёта, который пустовал с прошлого месяца, учитываются дни после первого пополнения.
        bool isEmpty = balances[0] <= 0 && GetMorningBalances(openingBalance, changes, from.AddMonths(-1)).Min() <= 0;
        decimal[] counted = isEmpty ? balances.SkipWhile(balance => balance <= 0).ToArray() : balances;

        return counted.Length == 0 ? 0 : Round(GetYearInterest(counted.Min()) * counted.Length / daysInYear);

        decimal GetYearInterest(decimal balance)
        {
            decimal amount = Math.Max(0, balance);
            decimal limited = Math.Min(amount, rateLimit ?? amount);

            return ((limited * rate) + ((amount - limited) * (baseRate ?? 0))) / PERCENT;
        }
    }

    private static decimal[] GetMorningBalances(decimal openingBalance, IReadOnlyList<BalanceChange> changes, DateOnly from)
    {
        decimal balance = openingBalance + changes.Where(change => change.Date < from).Sum(change => change.Amount);
        Dictionary<DateOnly, decimal> byDay = changes.Where(change => change.Date >= from).ToDictionary(change => change.Date, change => change.Amount);
        decimal[] balances = new decimal[DateTime.DaysInMonth(from.Year, from.Month)];

        for (int day = 0; day < balances.Length; day++)
        {
            balances[day] = balance;
            balance += byDay.GetValueOrDefault(from.AddDays(day));
        }

        return balances;
    }

    private static decimal Round(decimal amount)
    {
        return decimal.Round(amount, BudgetLimits.AMOUNT_SCALE, MidpointRounding.AwayFromZero);
    }
}
