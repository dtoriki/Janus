using System.Runtime.CompilerServices;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Читает сделки, бумаги и историю стоимости брокерских счетов одного пользователя, а также общий справочник бумаг.
 */
internal sealed class BrokerageReader
{
    private readonly JanusBudgetContext _context;
    private readonly BudgetReader _budget;
    private readonly Portfolio _portfolio;

    public BrokerageReader(JanusBudgetContext context, BudgetReader budget, Portfolio portfolio)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(budget);
        ArgumentNullException.ThrowIfNull(portfolio);

        _context = context;
        _budget = budget;
        _portfolio = portfolio;
    }

    public async IAsyncEnumerable<HoldingDetails> GetHoldingsAsync(
        Guid userId,
        Guid accountId,
        DateOnly on,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Dictionary<Guid, HoldingDetails[]> holdings = await _portfolio.GetHoldingsAsync(userId, on, cancellationToken, accountId).ConfigureAwait(false);
        foreach (HoldingDetails holding in holdings.GetValueOrDefault(accountId) ?? [])
        {
            yield return holding;
        }
    }

    public async IAsyncEnumerable<TradeDetails> GetTradesAsync(
        Guid userId,
        Guid accountId,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Dictionary<Guid, decimal> profits = await _portfolio.GetSalesAsync(userId, DateOnly.MaxValue, cancellationToken, accountId)
            .ToDictionaryAsync(sale => sale.TradeId, sale => sale.Profit, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        IAsyncEnumerable<TradeDetails> trades = GetTrades(userId, accountId)
            .OrderByDescending(trade => trade.Date)
            .ThenByDescending(trade => trade.CreatedAtUtc)
            .ThenByDescending(trade => trade.Id)
            .Select(trade => new TradeDetails(
                trade.Id,
                trade.Kind,
                trade.Date,
                new SecurityDetails(trade.SecurityId, trade.Security!.Code, trade.Security.Name, trade.Security.Kind, null, null),
                trade.Quantity,
                trade.Amount,
                trade.Fee,
                trade.AffectsMoney,
                null))
            .AsAsyncEnumerable();
        await foreach (TradeDetails trade in trades.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return profits.TryGetValue(trade.Id, out decimal profit) ? trade with { Profit = profit } : trade;
        }
    }

    // Бумага подходит, если каждое слово найдено в её коде, ISIN или названиях. Сначала идут совпавшие по коду, затем акции и фонды.
    public async IAsyncEnumerable<SecurityDetails> SearchSecuritiesAsync(
        string text,
        int limit,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string[] words = text.ToLowerInvariant().Replace('ё', 'е').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            yield break;
        }

        IQueryable<SecurityEntity> found = _context.Securities.AsNoTracking();
        foreach (string word in words)
        {
            found = found.Where(security => security.Code.ToLower().Contains(word)
                || security.Isin!.ToLower().Contains(word)
                || security.Name.ToLower().Replace("ё", "е").Contains(word)
                || security.FullName.ToLower().Replace("ё", "е").Contains(word));
        }

        // Массив нужен: цены запрашиваются сразу для всех найденных бумаг.
        string first = words[0];
        SecurityEntity[] securities = await found
            .OrderByDescending(security => security.Code.ToLower() == first)
            .ThenByDescending(security => security.Kind == SecurityKind.Share)
            .ThenByDescending(security => security.Kind == SecurityKind.Fund)
            .ThenBy(security => security.Name)
            .ThenBy(security => security.Code)
            .Take(limit)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, SecurityPrice> prices = await _portfolio.GetPricesAsync(securities, cancellationToken).ConfigureAwait(false);
        foreach (SecurityEntity security in securities)
        {
            SecurityPrice? price = prices.GetValueOrDefault(security.Id);

            yield return new SecurityDetails(security.Id, security.Code, security.Name, security.Kind, price?.Price, price?.PricedAt);
        }
    }

    /*
     * Цены бумаги по торговым дням. Последние известные цены заменяют сохранённые за тот же день.
     * До первой сделки дня известна только цена закрытия предыдущего, поэтому его сохранённые цены остаются.
     * Купонный доход в цены не входит: после выплаты купона он обнуляется, и это выглядело бы падением цены.
     */
    public async IAsyncEnumerable<SecurityCandle> GetCandlesAsync(
        Guid securityId,
        DateOnly from,
        DateOnly to,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        SecurityEntity? security = await _context.Securities
            .AsNoTracking()
            .FirstOrDefaultAsync(security => security.Id == securityId, cancellationToken)
            .ConfigureAwait(false);
        if (security is null)
        {
            yield break;
        }

        // Последняя цена читается до сохранённых: соединение не выполняет второй запрос, пока не прочитан первый.
        Dictionary<Guid, SecurityPrice> prices = await _portfolio.GetPricesAsync([security], cancellationToken).ConfigureAwait(false);
        SecurityPrice? last = prices.GetValueOrDefault(securityId);
        SecurityCandle? latest = last is null ? null : CreateCandle(Portfolio.GetTradingDay(last), last);
        if (latest?.Date < from || latest?.Date > to)
        {
            latest = null;
        }

        IAsyncEnumerable<SecurityCandle> candles = _context.SecurityPrices
            .AsNoTracking()
            .Where(price => price.SecurityId == securityId && price.Date >= from && price.Date <= to)
            .OrderBy(price => price.Date)
            .Select(price => new SecurityCandle(price.Date, price.Open, price.High, price.Low, price.Price))
            .AsAsyncEnumerable();
        await foreach (SecurityCandle candle in candles.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            bool isReached = candle.Date >= latest?.Date;
            bool isReplaced = candle.Date == latest?.Date && last?.Open is not null;
            bool isKept = candle.Date == latest?.Date && last?.Open is null;
            if (isReached && !isKept)
            {
                yield return latest!;
            }

            if (!isReplaced)
            {
                yield return candle;
            }

            latest = isReached ? null : latest;
        }

        if (latest is not null)
        {
            yield return latest;
        }
    }

    /*
     * Стоимость счёта по дням. До первой операции или сделки точек нет.
     */
    public async IAsyncEnumerable<AccountValue> GetValuesAsync(
        Guid userId,
        Guid accountId,
        DateOnly from,
        DateOnly to,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        DateOnly? firstDay = await _budget.GetFirstDayAsync(userId, accountId, cancellationToken).ConfigureAwait(false);
        if (firstDay is null || firstDay > to)
        {
            yield break;
        }

        DateOnly start = from > firstDay.Value ? from : firstDay.Value;

        // Шаг отсчитывается от последнего дня, чтобы он всегда попадал в ответ.
        int step = ((to.DayNumber - start.DayNumber) / BudgetLimits.VALUE_HISTORY_MAX_POINTS) + 1;
        DateOnly[] days = Enumerable.Range(start.DayNumber, to.DayNumber - start.DayNumber + 1)
            .Where(day => (to.DayNumber - day) % step == 0)
            .Select(DateOnly.FromDayNumber)
            .ToArray();

        // Массив нужен: остатки читаются из базы своими запросами, а стоимость бумаг к этому времени уже должна быть прочитана.
        decimal[] values = await _portfolio.GetValuesAsync(userId, days, cancellationToken, accountId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        int index = 0;
        IAsyncEnumerable<DailyBalance> balances = _budget.GetDailyBalancesAsync(userId, start, to, accountId, cancellationToken);
        await foreach (DailyBalance balance in balances.ConfigureAwait(false))
        {
            if (balance.Date == days[index])
            {
                yield return new AccountValue(balance.Date, balance.Balance, values[index]);

                index++;
            }
        }
    }

    private IQueryable<TradeEntity> GetTrades(Guid userId, Guid accountId)
    {
        return _context.Trades.AsNoTracking().Where(trade => trade.UserId == userId && trade.AccountId == accountId);
    }

    private static SecurityCandle CreateCandle(DateOnly day, SecurityPrice price)
    {
        decimal close = price.Price - price.AccruedInterest;
        decimal open = price.Open ?? close;

        return new SecurityCandle(
            day,
            open,
            Math.Max(price.High ?? close, Math.Max(open, close)),
            Math.Min(price.Low ?? close, Math.Min(open, close)),
            close);
    }
}
