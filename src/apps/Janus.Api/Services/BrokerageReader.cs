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

    public async Task<HoldingDetails[]> GetHoldingsAsync(Guid userId, Guid accountId, DateOnly on, CancellationToken cancellationToken)
    {
        Dictionary<Guid, HoldingDetails[]> holdings = await _portfolio.GetHoldingsAsync(userId, on, cancellationToken, accountId).ConfigureAwait(false);

        return holdings.GetValueOrDefault(accountId) ?? [];
    }

    public async IAsyncEnumerable<TradeDetails> GetTradesAsync(
        Guid userId,
        Guid accountId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        SaleResult[] sales = await _portfolio.GetSalesAsync(userId, DateOnly.MaxValue, cancellationToken, accountId).ConfigureAwait(false);
        Dictionary<Guid, decimal> profits = sales.ToDictionary(sale => sale.TradeId, sale => sale.Profit);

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
    public async Task<SecurityDetails[]> SearchSecuritiesAsync(string text, int limit, CancellationToken cancellationToken)
    {
        string[] words = text.ToLowerInvariant().Replace('ё', 'е').Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return [];
        }

        IQueryable<SecurityEntity> found = _context.Securities.AsNoTracking();
        foreach (string word in words)
        {
            found = found.Where(security => security.Code.ToLower().Contains(word)
                || security.Isin!.ToLower().Contains(word)
                || security.Name.ToLower().Replace("ё", "е").Contains(word)
                || security.FullName.ToLower().Replace("ё", "е").Contains(word));
        }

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

        return securities
            .Select(security => new SecurityDetails(
                security.Id,
                security.Code,
                security.Name,
                security.Kind,
                prices.GetValueOrDefault(security.Id)?.Price,
                prices.GetValueOrDefault(security.Id)?.PricedAt))
            .ToArray();
    }

    /*
     * Цены бумаги по торговым дням. Последние известные цены заменяют сохранённые за тот же день.
     * До первой сделки дня известна только цена закрытия предыдущего, поэтому его сохранённые цены остаются.
     * Купонный доход в цены не входит: после выплаты купона он обнуляется, и это выглядело бы падением цены.
     */
    public async Task<SecurityCandle[]> GetCandlesAsync(Guid securityId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        SecurityEntity? security = await _context.Securities
            .AsNoTracking()
            .FirstOrDefaultAsync(security => security.Id == securityId, cancellationToken)
            .ConfigureAwait(false);
        if (security is null)
        {
            return [];
        }

        SecurityCandle[] candles = await _context.SecurityPrices
            .AsNoTracking()
            .Where(price => price.SecurityId == securityId && price.Date >= from && price.Date <= to)
            .OrderBy(price => price.Date)
            .Select(price => new SecurityCandle(price.Date, price.Open, price.High, price.Low, price.Price))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, SecurityPrice> prices = await _portfolio.GetPricesAsync([security], cancellationToken).ConfigureAwait(false);
        if (!prices.TryGetValue(securityId, out SecurityPrice? last))
        {
            return candles;
        }

        DateOnly day = Portfolio.GetTradingDay(last);

        if (day < from || day > to || (last.Open is null && candles.Any(candle => candle.Date == day)))
        {
            return candles;
        }

        return candles
            .Where(candle => candle.Date != day)
            .Append(CreateCandle(day, last))
            .OrderBy(candle => candle.Date)
            .ToArray();
    }

    /*
     * Стоимость счёта по дням. До первой операции или сделки точек нет.
     */
    public async IAsyncEnumerable<AccountValue> GetValuesAsync(
        Guid userId,
        Guid accountId,
        DateOnly from,
        DateOnly to,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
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
        decimal[] values = await _portfolio.GetValuesAsync(userId, days, cancellationToken, accountId).ConfigureAwait(false);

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
