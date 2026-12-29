using System.Runtime.CompilerServices;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Считает по сделкам, какие бумаги есть на счетах пользователя, и узнаёт их последние цены. Цена берётся из хранилища,
 * которое обновляется раз в минуту. Если оно недоступно, цены в нём нет или она старше последней цены закрытия,
 * подходит цена закрытия из базы.
 */
internal sealed class Portfolio
{
    // Московское время. У цены закрытия известен только день, и полдень приходится на него в любом российском часовом поясе.
    private static readonly TimeSpan _exchangeOffset = TimeSpan.FromHours(3);
    private static readonly TimeOnly _noon = new(12, 0);

    private readonly JanusBudgetContext _context;
    private readonly IQuoteStore _quotes;
    private readonly ILogger<Portfolio> _logger;

    public Portfolio(JanusBudgetContext context, IQuoteStore quotes, ILogger<Portfolio> logger)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(quotes);
        ArgumentNullException.ThrowIfNull(logger);

        _context = context;
        _quotes = quotes;
        _logger = logger;
    }

    // Возвращает бумаги, которые были на счетах в конце указанного дня, с последними известными ценами. Счетов без бумаг в словаре нет.
    public async Task<Dictionary<Guid, HoldingDetails[]>> GetHoldingsAsync(
        Guid userId,
        DateOnly on,
        CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        TradeEntity[] trades = await GetTrades(userId, on, accountId).ToArrayAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<(Guid AccountId, Guid SecurityId), Position> positions = [];
        foreach (TradeEntity trade in Position.Order(trades))
        {
            Apply(positions, trade);
        }

        KeyValuePair<(Guid AccountId, Guid SecurityId), Position>[] held = positions.Where(pair => pair.Value.Quantity > 0).ToArray();
        Dictionary<Guid, SecurityPrice> prices = await GetPricesAsync(
            held.Select(pair => pair.Value.Security).DistinctBy(security => security.Id).ToArray(),
            cancellationToken).ConfigureAwait(false);

        return held
            .GroupBy(pair => pair.Key.AccountId)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(pair => CreateHolding(pair.Value, prices.GetValueOrDefault(pair.Key.SecurityId)))
                    .OrderBy(holding => holding.Security.Kind)
                    .ThenByDescending(holding => holding.Value)
                    .ThenBy(holding => holding.Security.Code)
                    .ToArray());
    }

    /*
     * Стоимость всех бумаг в конце каждого из указанных дней, которые идут по возрастанию. Бумага оценивается по последней цене
     * закрытия на этот день, а в дни после неё — по последней известной цене. Пока цены нет, бумага стоит столько, сколько за неё заплачено без комиссий.
     */
    public async IAsyncEnumerable<decimal> GetValuesAsync(
        Guid userId,
        IReadOnlyList<DateOnly> days,
        [EnumeratorCancellation] CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        if (days.Count == 0)
        {
            yield break;
        }

        TradeEntity[] trades = await GetTrades(userId, days[^1], accountId).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SortedList<DateOnly, decimal>> prices = trades.Length == 0
            ? []
            : await GetPriceHistoryAsync(trades, days[0], days[^1], cancellationToken).ConfigureAwait(false);
        TradeEntity[] ordered = Position.Order(trades).ToArray();
        Dictionary<(Guid AccountId, Guid SecurityId), Position> positions = [];
        int applied = 0;
        foreach (DateOnly day in days)
        {
            for (; applied < ordered.Length && ordered[applied].Date <= day; applied++)
            {
                Apply(positions, ordered[applied]);
            }

            yield return positions.Values.Sum(position => GetValue(position, prices[position.Security.Id], day));
        }
    }

    // Возвращает результаты всех продаж по указанный день. Они зависят и от более ранних покупок, поэтому сделки читаются с первой.
    public async IAsyncEnumerable<SaleResult> GetSalesAsync(
        Guid userId,
        DateOnly to,
        [EnumeratorCancellation] CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        TradeEntity[] trades = await GetTrades(userId, to, accountId).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid AccountId, Guid SecurityId), Position> positions = [];
        foreach (TradeEntity trade in Position.Order(trades))
        {
            decimal profit = Apply(positions, trade);
            if (trade.Kind == TradeKind.Sell)
            {
                yield return new SaleResult(trade.Id, trade.AccountId, trade.Date, profit);
            }
        }
    }

    // Возвращает последние цены по идентификаторам бумаг. Бумаг, цена которых неизвестна, в словаре нет.
    public async Task<Dictionary<Guid, SecurityPrice>> GetPricesAsync(IReadOnlyCollection<SecurityEntity> securities, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, Quote> quotes = await GetQuotesAsync(securities, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SecurityPrice> prices = securities
            .Where(security => quotes.TryGetValue(security.Code, out Quote? quote) && !IsStale(quote, security))
            .ToDictionary(security => security.Id, security => CreatePrice(quotes[security.Code]));

        Guid[] missing = securities.Select(security => security.Id).Where(id => !prices.ContainsKey(id)).ToArray();
        if (missing.Length == 0)
        {
            return prices;
        }

        IAsyncEnumerable<SecurityPriceEntity> closes = GetLastCloses(missing, _context.SecurityPrices).AsNoTracking().AsAsyncEnumerable();
        await foreach (SecurityPriceEntity close in closes.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            prices.Add(
                close.SecurityId,
                new SecurityPrice(close.Price + close.AccruedInterest, null, new DateTimeOffset(close.Date, _noon, _exchangeOffset), close.AccruedInterest));
        }

        return prices;
    }

    // Возвращает торговый день, к которому относится цена.
    public static DateOnly GetTradingDay(SecurityPrice price)
    {
        return GetTradingDay(price.PricedAt);
    }

    private IQueryable<TradeEntity> GetTrades(Guid userId, DateOnly to, Guid? accountId)
    {
        return _context.Trades
            .AsNoTracking()
            .Include(trade => trade.Security)
            .Where(trade => trade.UserId == userId && trade.Date <= to && (accountId == null || trade.AccountId == accountId));
    }

    /*
     * Последняя из указанных цен каждой бумаги. Запрос начинается с бумаг, чтобы база искала последний день один раз на бумагу:
     * в условии на саму цену она искала бы его для каждой строки истории.
     */
    private IQueryable<SecurityPriceEntity> GetLastCloses(Guid[] securityIds, IQueryable<SecurityPriceEntity> closes)
    {
        return _context.Securities
            .Where(security => securityIds.Contains(security.Id))
            .Select(security => new
            {
                SecurityId = security.Id,
                Date = closes.Where(price => price.SecurityId == security.Id).Max(price => (DateOnly?)price.Date),
            })
            .Join(
                _context.SecurityPrices,
                last => last,
                price => new { price.SecurityId, Date = (DateOnly?)price.Date },
                (_, price) => price);
    }

    // Кроме цен за период нужна последняя цена до него: она действует, пока нет следующей.
    private async Task<Dictionary<Guid, SortedList<DateOnly, decimal>>> GetPriceHistoryAsync(
        TradeEntity[] trades,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        SecurityEntity[] securities = trades.Select(trade => trade.Security!).DistinctBy(security => security.Id).ToArray();
        Guid[] ids = securities.Select(security => security.Id).ToArray();
        Dictionary<Guid, SortedList<DateOnly, decimal>> prices = ids.ToDictionary(id => id, _ => new SortedList<DateOnly, decimal>());

        IAsyncEnumerable<SecurityPriceEntity> closes = _context.SecurityPrices
            .Where(price => ids.Contains(price.SecurityId) && price.Date >= from && price.Date <= to)
            .Concat(GetLastCloses(ids, _context.SecurityPrices.Where(price => price.Date < from)))
            .AsNoTracking()
            .OrderBy(price => price.Date)
            .AsAsyncEnumerable();
        await foreach (SecurityPriceEntity close in closes.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            prices[close.SecurityId].Add(close.Date, close.Price + close.AccruedInterest);
        }

        foreach ((Guid id, SecurityPrice price) in await GetPricesAsync(securities, cancellationToken).ConfigureAwait(false))
        {
            // Последняя цена важнее цены закрытия того же дня: по ней бумага оценена и в списке счетов, и суммы должны совпасть.
            prices[id][GetTradingDay(price)] = price.Price;
        }

        return prices;
    }

    private async Task<IReadOnlyDictionary<string, Quote>> GetQuotesAsync(IReadOnlyCollection<SecurityEntity> securities, CancellationToken cancellationToken)
    {
        try
        {
            return await _quotes.GetAsync(securities.Select(security => security.Code).ToArray(), cancellationToken).ConfigureAwait(false);
        }
        catch (QuoteStoreException exception)
        {
            _logger.LogWarning(exception, "Последние цены недоступны, показаны цены закрытия.");

            return new Dictionary<string, Quote>();
        }
    }

    private static decimal Apply(Dictionary<(Guid AccountId, Guid SecurityId), Position> positions, TradeEntity trade)
    {
        (Guid AccountId, Guid SecurityId) key = (trade.AccountId, trade.SecurityId);
        if (!positions.TryGetValue(key, out Position? position))
        {
            position = new Position(trade.Security!);
            positions.Add(key, position);
        }

        return position.Apply(trade);
    }

    private static decimal GetValue(Position position, SortedList<DateOnly, decimal> prices, DateOnly on)
    {
        int index = FindLast(prices.Keys, on);

        return index < 0 || position.Quantity == 0
            ? position.Cost - position.Fees
            : decimal.Round(prices.Values[index] * position.Quantity, BudgetLimits.AMOUNT_SCALE);
    }

    // Возвращает индекс последнего дня не позже указанного либо -1.
    private static int FindLast(IList<DateOnly> days, DateOnly on)
    {
        int low = 0;
        int high = days.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (days[middle] <= on)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low - 1;
    }

    /*
     * Хранилище не удаляет цену, которая перестала обновляться, поэтому цена закрытия бывает новее. Её день записан в самой бумаге,
     * и запрос к базе для сравнения не нужен. За один и тот же день важнее последняя цена.
     */
    private static bool IsStale(Quote quote, SecurityEntity security)
    {
        return security.HistoryTill > GetTradingDay(quote.PricedAt);
    }

    private static DateOnly GetTradingDay(DateTimeOffset pricedAt)
    {
        return DateOnly.FromDateTime(pricedAt.ToOffset(_exchangeOffset).DateTime);
    }

    private static SecurityPrice CreatePrice(Quote quote)
    {
        return new SecurityPrice(
            quote.FullPrice,
            quote.PreviousPrice + quote.AccruedInterest,
            quote.PricedAt,
            quote.AccruedInterest,
            quote.Open,
            quote.High,
            quote.Low);
    }

    private static HoldingDetails CreateHolding(Position position, SecurityPrice? price)
    {
        SecurityEntity security = position.Security;

        return new HoldingDetails(
            new SecurityDetails(security.Id, security.Code, security.Name, security.Kind, price?.Price, price?.PricedAt),
            position.Quantity,
            position.Cost,
            price?.PreviousPrice,
            position.Fees);
    }
}
