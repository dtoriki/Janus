using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud;

/*
 * Названия категорий, линий рисунка, дат и периодов на языке страницы.
 */
internal static class BudgetLabels
{
    private const char SPACE = ' ';
    private const char NO_BREAK_SPACE = '\u00a0';
    private const int NUMBER_DIGITS = 4;

    public static string GetCategory(IStringLocalizer localizer, string? category)
    {
        return category ?? localizer[BudgetMudTexts.NO_CATEGORY];
    }

    public static string GetLane(IStringLocalizer localizer, JanusMask mask, FlowLane lane, FlowGrouping grouping, IReadOnlyList<MccDetails> mccs)
    {
        if (lane.NameKey is not null)
        {
            return localizer[lane.NameKey];
        }

        return (grouping, lane.IsRest, lane.Key) switch
        {
            (FlowGrouping.Mcc, true, _) => localizer[BudgetMudTexts.MCC_REST],
            (FlowGrouping.Mcc, false, null) => localizer[BudgetMudTexts.NO_MCC],
            (FlowGrouping.Mcc, false, string code) => MccNames.GetName(mccs, code),
            (FlowGrouping.Title, true, _) => localizer[BudgetMudTexts.TITLE_REST],
            (FlowGrouping.Title, false, string title) => lane.IsSensitive ? mask.Protect(title) : title,
            (FlowGrouping.Title, false, null) => localizer[BudgetMudTexts.NO_TITLE],
            (_, true, _) => localizer[BudgetMudTexts.CATEGORY_REST],
            _ => GetCategory(localizer, lane.Key),
        };
    }

    public static string GetOperation(IStringLocalizer localizer, JanusMask mask, OperationDetails operation)
    {
        return mask.Show(operation, nameof(operation.Title))
            ?? (operation.IsTransfer ? localizer[BudgetMudTexts.TRANSFER] : GetCategory(localizer, operation.Category));
    }

    // Последние цифры номера счёта: по ним его узнают и в приложении банка. Отметка маски короче номера и остаётся как есть.
    public static string GetNumber(string number)
    {
        return number.Length > NUMBER_DIGITS ? $"··{number[^NUMBER_DIGITS..]}" : number;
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

    public static string GetChange(IStringLocalizer localizer, JanusMask mask, BudgetPeriodKind kind, decimal change)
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

        return localizer[key, new MoneyText(mask).FormatChange(change)];
    }

    /*
     * Прогноз до ближайшего планового дохода, а если его нет — на весь показанный срок.
     * Остатки передаются начиная с сегодняшнего дня.
     */
    public static string GetForecast(
        IStringLocalizer localizer,
        JanusMask mask,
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
            (true, true) => localizer[BudgetMudTexts.FORECAST_SHORT, incomeDay, Format(mask, -lowest.Balance)],
            (true, false) => localizer[BudgetMudTexts.FORECAST_ENOUGH, incomeDay, lowestDay, Format(mask, lowest.Balance)],
            (false, true) => localizer[BudgetMudTexts.FORECAST_SHORT_ON, GetDate(localizer, lowest.Date, today), Format(mask, -lowest.Balance)],
            _ => localizer[BudgetMudTexts.FORECAST_LOWEST, lowestDay, Format(mask, lowest.Balance)],
        };
    }

    // Прогноз кредитного счёта: главное — не выйти за лимит. Остатки передаются начиная с сегодняшнего дня.
    public static string GetCreditForecast(
        IStringLocalizer localizer,
        JanusMask mask,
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
            ? localizer[BudgetMudTexts.FORECAST_LIMIT, GetDate(localizer, lowest.Date, today), Format(mask, -lowest.Balance - limit)]
            : localizer[BudgetMudTexts.FORECAST_CREDIT_DEBT, Format(mask, -lowest.Balance)];
    }

    // Заголовок группы, в которой счёт стоит в списке.
    public static string GetAccountGroup(AccountDetails account)
    {
        return account switch
        {
            CreditAccountDetails => BudgetMudTexts.ACCOUNTS_CREDIT,
            BrokerageAccountDetails => BudgetMudTexts.ACCOUNTS_BROKERAGE,
            _ => BudgetMudTexts.ACCOUNTS_OWN,
        };
    }

    // Денег на счёте не бывает меньше нуля: отрицательный остаток кредитного счёта — это долг, и он выводится без минуса.
    public static string GetBalance(IStringLocalizer localizer, JanusMask mask, decimal balance, bool isCredit)
    {
        return isCredit && balance < 0 ? localizer[BudgetMudTexts.CREDIT_DEBT_AMOUNT, Format(mask, -balance)] : Format(mask, balance);
    }

    // Сумма счёта в списке. У брокерского счёта это стоимость вместе с бумагами.
    public static string GetBalance(IStringLocalizer localizer, JanusMask mask, AccountDetails account)
    {
        return GetBalance(localizer, mask, account.TotalValue, account is CreditAccountDetails);
    }

    // Сумма группы счетов одного вида. Если в ней есть долг, показан только он.
    public static string GetGroupBalance(IStringLocalizer localizer, JanusMask mask, IReadOnlyList<AccountDetails> accounts)
    {
        decimal debt = AccountTotals.GetCreditDebt(accounts);

        return debt > 0
            ? GetBalance(localizer, mask, -debt, isCredit: true)
            : Format(mask, accounts.Sum(account => account.TotalValue));
    }

    // Подпись линии «Потока», в которой деньги пришли со счетов особого вида или ушли на них.
    public static string GetAccountKind(IStringLocalizer localizer, string kind, bool isIncoming)
    {
        return kind switch
        {
            AccountKinds.CREDIT => localizer[isIncoming ? BudgetMudTexts.CREDIT_IN : BudgetMudTexts.CREDIT_OUT],
            AccountKinds.BROKERAGE => localizer[isIncoming ? BudgetMudTexts.BROKERAGE_IN : BudgetMudTexts.BROKERAGE_OUT],
            AccountKinds.EXTERNAL => localizer[isIncoming ? BudgetMudTexts.EXTERNAL_IN : BudgetMudTexts.EXTERNAL_OUT],
            AccountKinds.TRADES => localizer[isIncoming ? BudgetMudTexts.TRADES_IN : BudgetMudTexts.TRADES_OUT],
            _ => kind,
        };
    }

    // Подпись кредитного счёта в списке: до какого дня вернуть долг и какой у счёта лимит.
    public static string GetCredit(IStringLocalizer localizer, JanusMask mask, CreditAccountDetails account, DateOnly today)
    {
        string limit = Format(mask, account.Limit);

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

    // Подпись брокерского счёта в списке: изменение за день и деньги, которые не вложены в бумаги.
    public static string GetBrokerage(IStringLocalizer localizer, JanusMask mask, BrokerageAccountDetails account)
    {
        string freeMoney = localizer[BudgetMudTexts.BROKERAGE_NOTE, Format(mask, account.Balance)];

        return account.DayChange == 0 ? freeMoney : $"{localizer[BudgetMudTexts.DAY_CHANGE_NOTE, new MoneyText(mask).FormatChange(account.DayChange)]} · {freeMoney}";
    }

    // Подпись накопительного счёта в списке: ставка и ожидаемая выплата. Пока ставка неизвестна, назван способ начисления.
    public static string GetSavings(IStringLocalizer localizer, JanusMask mask, SavingsAccountDetails account, DateOnly today)
    {
        if (account.CurrentRate is null)
        {
            return localizer[GetFixedInterestBasis(account.Basis)];
        }

        string rate = FormatRate(account.CurrentRate.Value);

        return account.ExpectedInterest > 0
            ? $"{rate} · {localizer[BudgetMudTexts.SAVINGS_NOTE, GetDate(localizer, GetMonthEnd(today), today), Format(mask, account.ExpectedInterest.Value)]}"
            : rate;
    }

    public static string GetInterestBasis(InterestBasis basis)
    {
        return basis == InterestBasis.MonthlyMinimum ? BudgetMudTexts.BASIS_MINIMUM : BudgetMudTexts.BASIS_DAILY;
    }

    // Способ начисления созданного счёта: его нельзя изменить, поэтому он назван целой фразой.
    public static string GetFixedInterestBasis(InterestBasis basis)
    {
        return basis == InterestBasis.MonthlyMinimum ? BudgetMudTexts.INTEREST_MINIMUM : BudgetMudTexts.INTEREST_DAILY;
    }

    public static string FormatRate(decimal rate)
    {
        return rate.ToString("0.##", CultureInfo.CurrentCulture) + "\u00a0%";
    }

    // Проценты банк выплачивает в последний день месяца.
    public static DateOnly GetMonthEnd(DateOnly date)
    {
        return new DateOnly(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));
    }

    // Прибыль в рублях и в процентах от потраченного.
    public static string GetProfit(JanusMask mask, decimal profit, decimal cost)
    {
        string sum = new MoneyText(mask).FormatChange(profit);

        return cost == 0 ? sum : $"{sum} ({MoneyText.FormatShareChange(profit / cost)})";
    }

    public static string GetSecurityKind(SecurityKind kind)
    {
        return kind switch
        {
            SecurityKind.Share => BudgetMudTexts.KIND_SHARES,
            SecurityKind.Fund => BudgetMudTexts.KIND_FUNDS,
            _ => BudgetMudTexts.KIND_BONDS,
        };
    }

    // Подпись бумаги: количество с ценой, прибыль с комиссией и без неё и изменение за день. Без цены остаётся только количество.
    public static string GetHolding(IStringLocalizer localizer, JanusMask mask, HoldingDetails holding)
    {
        string quantity = GetQuantity(mask, holding, nameof(holding.Quantity), holding.Quantity);

        if (holding.Security.Price is null)
        {
            return localizer[BudgetMudTexts.QUANTITY, quantity];
        }

        string position = localizer[BudgetMudTexts.QUANTITY_AND_PRICE, quantity, MoneyText.FormatPrice(holding.Security.Price.Value)];
        string? withoutFees = holding.Fees == 0
            ? null
            : localizer[BudgetMudTexts.PROFIT_BEFORE_FEES_NOTE, GetProfit(mask, holding.ProfitBeforeFees, holding.Cost - holding.Fees)].Value;
        string? change = holding.DayChange == 0 ? null : localizer[BudgetMudTexts.DAY_CHANGE_NOTE, new MoneyText(mask).FormatChange(holding.DayChange)].Value;

        return string.Join(" · ", new string?[] { position, GetProfit(mask, holding.Profit, holding.Cost), withoutFees, change }.Where(part => part is not null));
    }

    // Подпись сделки: день, количество, комиссия и отметка о том, что деньги счёта не изменились.
    public static string GetTrade(IStringLocalizer localizer, JanusMask mask, TradeDetails trade, DateOnly today)
    {
        string? fee = trade.Fee == 0 ? null : localizer[BudgetMudTexts.TRADE_FEE, Format(mask, trade.Fee)].Value;
        string? note = trade.AffectsMoney ? null : localizer[BudgetMudTexts.TRADE_WITHOUT_MONEY].Value;
        string quantity = localizer[BudgetMudTexts.QUANTITY, GetQuantity(mask, trade, nameof(trade.Quantity), trade.Quantity)];

        return string.Join(" · ", new string?[] { GetDay(localizer, trade.Date, today), quantity, fee, note }.Where(part => part is not null));
    }

    // Число бумаг: вместе с ценой, известной всем, оно выдаёт сумму.
    private static string GetQuantity(JanusMask mask, object item, string property, long quantity)
    {
        string text = quantity.ToString("N0", CultureInfo.CurrentCulture);

        return SensitiveFields.IsSensitive(item, property) ? mask.Protect(text) : text;
    }

    // Время цен по часам пользователя. День назван, только если он не сегодняшний.
    public static string GetPriceTime(IStringLocalizer localizer, DateTimeOffset pricedAt, DateOnly today)
    {
        DateTime time = pricedAt.LocalDateTime;
        string clock = time.ToString("t", CultureInfo.CurrentCulture);
        DateOnly date = DateOnly.FromDateTime(time);

        return date == today ? clock : $"{GetDate(localizer, date, today)}, {clock}";
    }

    public static string GetRepayment(IStringLocalizer localizer, JanusMask mask, CreditRepayment repayment, DateOnly today)
    {
        string key = repayment.DueOn < today ? BudgetMudTexts.REPAYMENT_OVER : BudgetMudTexts.REPAYMENT_DUE;

        return localizer[key, mask.Show(repayment.Account, nameof(repayment.Account.Name))!, GetDate(localizer, repayment.DueOn, today), Format(mask, repayment.Amount)];
    }

    // Итоги относятся ко всем найденным операциям. Сумма, которой нет, не выводится.
    public static string GetSearchSummary(IStringLocalizer localizer, JanusMask mask, OperationSearchResult? result)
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
        string? expenses = result.Expenses > 0 ? localizer[BudgetMudTexts.SEARCH_EXPENSES, Format(mask, result.Expenses)].Value : null;
        string? income = result.Income > 0 ? localizer[BudgetMudTexts.SEARCH_INCOME, Format(mask, result.Income)].Value : null;

        return string.Join(" · ", new string?[] { count, expenses, income }.Where(part => part is not null));
    }

    private static string Format(JanusMask mask, decimal amount)
    {
        return new MoneyText(mask).Format(amount);
    }

    public static string GetMonth(DateOnly date)
    {
        return CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(date.Month);
    }

    private static string Capitalize(string text)
    {
        return char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];
    }
}
