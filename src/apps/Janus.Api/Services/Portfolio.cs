using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Считает по сделкам, какие бумаги есть на счетах пользователя, и узнаёт их последние цены. Цена берётся из хранилища,
 * которое обновляется раз в минуту. Если оно недоступно или цены в нём нет, подходит последняя цена закрытия из базы.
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
        TradeEntity[] trades = await GetTradesAsync(userId, on, accountId, cancellationToken).ConfigureAwait(false);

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
    public async Task<decimal[]> GetValuesAsync(
        Guid userId,
        IReadOnlyList<DateOnly> days,
        CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        decimal[] values = new decimal[days.Count];
        if (days.Count == 0)
        {
            return values;
        }

        TradeEntity[] trades = await GetTradesAsync(userId, days[^1], accountId, cancellationToken).ConfigureAwait(false);
        if (trades.Length == 0)
        {
            return values;
        }

        Dictionary<Guid, SortedList<DateOnly, decimal>> prices = await GetPriceHistoryAsync(trades, days[0], days[^1], cancellationToken).ConfigureAwait(false);
        TradeEntity[] ordered = Position.Order(trades).ToArray();
        Dictionary<(Guid AccountId, Guid SecurityId), Position> positions = [];
        int applied = 0;
        for (int index = 0; index < days.Count; index++)
        {
            for (; applied < ordered.Length && ordered[applied].Date <= days[index]; applied++)
            {
                Apply(positions, ordered[applied]);
            }

            values[index] = positions.Values.Sum(position => GetValue(position, prices[position.Security.Id], days[index]));
        }

        return values;
    }

    // Возвращает результаты всех продаж по указанный день. Они зависят и от более ранних покупок, поэтому сделки читаются с первой.
    public async Task<SaleResult[]> GetSalesAsync(Guid userId, DateOnly to, CancellationToken cancellationToken, Guid? accountId = null)
    {
        TradeEntity[] trades = await GetTradesAsync(userId, to, accountId, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid AccountId, Guid SecurityId), Position> positions = [];
        List<SaleResult> sales = [];
        foreach (TradeEntity trade in Position.Order(trades))
        {
            decimal profit = Apply(positions, trade);
            if (trade.Kind == TradeKind.Sell)
            {
                sales.Add(new SaleResult(trade.Id, trade.AccountId, trade.Date, profit));
            }
        }

        return sales.ToArray();
    }

    // Возвращает последние цены по идентификаторам бумаг. Бумаг, цена которых неизвестна, в словаре нет.
    public async Task<Dictionary<Guid, SecurityPrice>> GetPricesAsync(IReadOnlyCollection<SecurityEntity> securities, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, Quote> quotes = await GetQuotesAsync(securities, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, SecurityPrice> prices = securities
            .Where(security => quotes.ContainsKey(security.Code))
            .ToDictionary(security => security.Id, security => CreatePrice(quotes[security.Code]));

        Guid[] missing = securities.Select(security => security.Id).Where(id => !prices.ContainsKey(id)).ToArray();
        if (missing.Length == 0)
        {
            return prices;
        }

        IAsyncEnumerable<SecurityPriceEntity> closes = _context.SecurityPrices
            .AsNoTracking()
            .Where(price => missing.Contains(price.SecurityId)
                && price.Date == _context.SecurityPrices.Where(other => other.SecurityId == price.SecurityId).Max(other => other.Date))
            .AsAsyncEnumerable();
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
        return DateOnly.FromDateTime(price.PricedAt.ToOffset(_exchangeOffset).DateTime);
    }

    private Task<TradeEntity[]> GetTradesAsync(Guid userId, DateOnly to, Guid? accountId, CancellationToken cancellationToken)
    {
        return _context.Trades
            .AsNoTracking()
            .Include(trade => trade.Security)
            .Where(trade => trade.UserId == userId && trade.Date <= to && (accountId == null || trade.AccountId == accountId))
            .ToArrayAsync(cancellationToken);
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
            .AsNoTracking()
            .Where(price => ids.Contains(price.SecurityId)
                && price.Date <= to
                && (price.Date >= from
                    || price.Date == _context.SecurityPrices
                        .Where(other => other.SecurityId == price.SecurityId && other.Date < from)
                        .Max(other => other.Date)))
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
