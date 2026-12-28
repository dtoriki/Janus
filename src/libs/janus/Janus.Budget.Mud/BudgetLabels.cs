using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud;

/*
 * Названия категорий, линий рисунка, дат и периодов на языке страницы.
 */
internal static class BudgetLabels
{
    private const char SPACE = ' ';
    private const char NO_BREAK_SPACE = '\u00a0';

    public static string GetCategory(IStringLocalizer localizer, string? category)
    {
        return category ?? localizer[BudgetMudTexts.NO_CATEGORY];
    }

    public static string GetLane(IStringLocalizer localizer, FlowLane lane, FlowGrouping grouping, IReadOnlyList<MccDetails> mccs)
    {
        return (grouping, lane.IsRest, lane.Key) switch
        {
            (FlowGrouping.Mcc, true, _) => localizer[BudgetMudTexts.MCC_REST],
            (FlowGrouping.Mcc, false, null) => localizer[BudgetMudTexts.NO_MCC],
            (FlowGrouping.Mcc, false, string code) => MccNames.GetName(mccs, code),
            (FlowGrouping.Title, true, _) => localizer[BudgetMudTexts.TITLE_REST],
            (FlowGrouping.Title, false, _) => lane.Key ?? localizer[BudgetMudTexts.NO_TITLE],
            (_, true, _) => localizer[BudgetMudTexts.CATEGORY_REST],
            _ => GetCategory(localizer, lane.Key),
        };
    }

    public static string GetOperation(IStringLocalizer localizer, OperationDetails operation)
    {
        return operation.Title
            ?? (operation.Kind == OperationKind.Transfer ? localizer[BudgetMudTexts.TRANSFER] : GetCategory(localizer, operation.Category));
    }

    public static string GetDay(IStringLocalizer localizer, DateOnly date, DateOnly today)
    {
        return (date.DayNumber - today.DayNumber) switch
        {
            0 => localizer[BudgetMudTexts.TODAY],
            -1 => localizer[BudgetMudTexts.YESTERDAY],
            1 => localizer[BudgetMudTexts.TOMORROW],
            _ => GetDate(localizer, date, today),
        };
    }

    // Год показан, только если он не текущий.
    public static string GetDate(IStringLocalizer localizer, DateOnly date, DateOnly today)
    {
        string format = date.Year == today.Year
            ? CultureInfo.CurrentCulture.DateTimeFormat.MonthDayPattern
            : localizer[BudgetMudTexts.DATE_WITH_YEAR_FORMAT];

        return date.ToString(format, CultureInfo.CurrentCulture).Replace(SPACE, NO_BREAK_SPACE);
    }

    public static string GetPeriod(IStringLocalizer localizer, BudgetPeriod period, DateOnly today)
    {
        (DateOnly from, DateOnly to) = period.GetRange(today);

        return period.Kind switch
        {
            BudgetPeriodKind.All => localizer[BudgetMudTexts.PERIOD_ALL],
            BudgetPeriodKind.Day => Capitalize(GetDay(localizer, from, today)),
            BudgetPeriodKind.Month => Capitalize($"{GetMonth(from)} {from.Year}"),
            BudgetPeriodKind.Custom when from == to => Capitalize(GetDay(localizer, from, today)),
            BudgetPeriodKind.Custom => $"{from.ToString("d", CultureInfo.CurrentCulture)} – {to.ToString("d", CultureInfo.CurrentCulture)}",
            _ => Capitalize($"{GetMonth(from)}{(from.Year == to.Year ? string.Empty : $" {from.Year}")} – {GetMonth(to)} {to.Year}"),
        };
    }

    public static string GetChange(IStringLocalizer localizer, BudgetPeriodKind kind, decimal change)
    {
        string key = kind switch
        {
            BudgetPeriodKind.Day => BudgetMudTexts.CHANGE_DAY,
            BudgetPeriodKind.Month => BudgetMudTexts.CHANGE_MONTH,
            BudgetPeriodKind.ThreeMonths => BudgetMudTexts.CHANGE_THREE_MONTHS,
            BudgetPeriodKind.SixMonths => BudgetMudTexts.CHANGE_SIX_MONTHS,
            BudgetPeriodKind.TwelveMonths => BudgetMudTexts.CHANGE_TWELVE_MONTHS,
            BudgetPeriodKind.All => BudgetMudTexts.CHANGE_ALL,
            _ => BudgetMudTexts.CHANGE_CUSTOM,
        };

        return localizer[key, MoneyText.FormatChange(change)];
    }

    /*
     * Прогноз до ближайшего планового дохода, а если его нет — на весь показанный срок.
     * Остатки передаются начиная с сегодняшнего дня.
     */
    public static string GetForecast(
        IStringLocalizer localizer,
        IReadOnlyList<DailyBalance> balances,
        IReadOnlyList<OperationDetails> planned,
        DateOnly today)
    {
        if (planned.Count == 0)
        {
            return localizer[BudgetMudTexts.FORECAST_EMPTY];
        }

        DateOnly? incomeOn = planned
            .Where(operation => operation.Kind == OperationKind.Income && operation.Date <= balances[^1].Date)
            .Min(operation => (DateOnly?)operation.Date);
        DailyBalance lowest = balances
            .Where(balance => incomeOn is null || balance.Date < incomeOn)
            .MinBy(balance => balance.Balance)!;
        string lowestDay = GetDay(localizer, lowest.Date, today);
        string incomeDay = incomeOn is null ? string.Empty : GetDate(localizer, incomeOn.Value, today);

        return (incomeOn is not null, lowest.Balance < 0) switch
        {
            (true, true) => localizer[BudgetMudTexts.FORECAST_SHORT, incomeDay, MoneyText.Format(-lowest.Balance)],
            (true, false) => localizer[BudgetMudTexts.FORECAST_ENOUGH, incomeDay, lowestDay, MoneyText.Format(lowest.Balance)],
            (false, true) => localizer[BudgetMudTexts.FORECAST_SHORT_ON, GetDate(localizer, lowest.Date, today), MoneyText.Format(-lowest.Balance)],
            _ => localizer[BudgetMudTexts.FORECAST_LOWEST, lowestDay, MoneyText.Format(lowest.Balance)],
        };
    }

    // Прогноз кредитного счёта: главное — не выйти за лимит. Остатки передаются начиная с сегодняшнего дня.
    public static string GetCreditForecast(
        IStringLocalizer localizer,
        IReadOnlyList<DailyBalance> balances,
        IReadOnlyList<OperationDetails> planned,
        decimal limit,
        DateOnly today)
    {
        if (planned.Count == 0)
        {
            return localizer[BudgetMudTexts.FORECAST_EMPTY];
        }

        DailyBalance lowest = balances.MinBy(balance => balance.Balance)!;
        if (lowest.Balance >= 0)
        {
            return localizer[BudgetMudTexts.FORECAST_NO_CREDIT_DEBT];
        }

        return -lowest.Balance > limit
            ? localizer[BudgetMudTexts.FORECAST_LIMIT, GetDate(localizer, lowest.Date, today), MoneyText.Format(-lowest.Balance - limit)]
            : localizer[BudgetMudTexts.FORECAST_CREDIT_DEBT, MoneyText.Format(-lowest.Balance)];
    }

    // Заголовок группы, в которой счёт стоит в списке.
    public static string GetAccountGroup(AccountDetails account)
    {
        return account is CreditAccountDetails ? BudgetMudTexts.ACCOUNTS_CREDIT : BudgetMudTexts.ACCOUNTS_OWN;
    }

    // Денег на счёте не бывает меньше нуля: отрицательный остаток кредитного счёта — это долг, и он выводится без минуса.
    public static string GetBalance(IStringLocalizer localizer, decimal balance, bool isCredit)
    {
        return isCredit && balance < 0 ? localizer[BudgetMudTexts.CREDIT_DEBT_AMOUNT, MoneyText.Format(-balance)] : MoneyText.Format(balance);
    }

    // Сумма группы счетов одного вида. Если в ней есть долг, показан только он.
    public static string GetGroupBalance(IStringLocalizer localizer, IReadOnlyList<AccountDetails> accounts)
    {
        decimal debt = AccountTotals.GetCreditDebt(accounts);

        return debt > 0
            ? GetBalance(localizer, -debt, isCredit: true)
            : MoneyText.Format(accounts.Sum(account => account.Balance));
    }

    // Подпись линии «Потока», в которой деньги пришли со счетов особого вида или ушли на них.
    public static string GetAccountKind(IStringLocalizer localizer, string kind, bool isIncoming)
    {
        return kind switch
        {
            AccountKinds.CREDIT => localizer[isIncoming ? BudgetMudTexts.CREDIT_IN : BudgetMudTexts.CREDIT_OUT],
            _ => kind,
        };
    }

    // Подпись кредитного счёта в списке: до какого дня вернуть долг и какой у счёта лимит.
    public static string GetCredit(IStringLocalizer localizer, CreditAccountDetails account, DateOnly today)
    {
        string limit = MoneyText.Format(account.Limit);

        if (account.Balance >= 0)
        {
            return localizer[BudgetMudTexts.CREDIT_NOTE_EMPTY, limit];
        }

        if (account.GraceEndsOn is null)
        {
            return localizer[BudgetMudTexts.CREDIT_NOTE_DEBT, limit];
        }

        string key = account.GraceEndsOn < today ? BudgetMudTexts.CREDIT_NOTE_OVER : BudgetMudTexts.CREDIT_NOTE_DUE;

        return localizer[key, GetDate(localizer, account.GraceEndsOn.Value, today), limit];
    }

    public static string GetRepayment(IStringLocalizer localizer, CreditRepayment repayment, DateOnly today)
    {
        string key = repayment.DueOn < today ? BudgetMudTexts.REPAYMENT_OVER : BudgetMudTexts.REPAYMENT_DUE;

        return localizer[key, repayment.AccountName, GetDate(localizer, repayment.DueOn, today), MoneyText.Format(repayment.Amount)];
    }

    // Итоги относятся ко всем найденным операциям. Сумма, которой нет, не выводится.
    public static string GetSearchSummary(IStringLocalizer localizer, OperationSearchResult? result)
    {
        if (result is null)
        {
            return localizer[BudgetMudTexts.SEARCH_HINT];
        }

        if (result.Count == 0)
        {
            return localizer[BudgetMudTexts.SEARCH_EMPTY];
        }

        string count = localizer[BudgetMudTexts.SEARCH_COUNT, result.Count.ToString("N0", CultureInfo.CurrentCulture)];
        string? expenses = result.Expenses > 0 ? localizer[BudgetMudTexts.SEARCH_EXPENSES, MoneyText.Format(result.Expenses)].Value : null;
        string? income = result.Income > 0 ? localizer[BudgetMudTexts.SEARCH_INCOME, MoneyText.Format(result.Income)].Value : null;

        return string.Join(" · ", new string?[] { count, expenses, income }.Where(part => part is not null));
    }

    private static string GetMonth(DateOnly date)
    {
        return CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(date.Month);
    }

    private static string Capitalize(string text)
    {
        return char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
    }
}
