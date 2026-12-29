using System.Runtime.CompilerServices;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes.Worker.Sources;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Updates;

/*
 * Загружает цены по дням для бумаг, по которым есть сделки: по вчерашний день, а если бумаги проданы — по последнюю сделку.
 * Начинается история раньше первой сделки: на графике свечей видны и предыдущие цены.
 * Загруженный промежуток записан в справочнике, поэтому пропуски после простоя и сделки задним числом дополняются сами.
 */
internal sealed class PriceHistory
{
    // Курс на праздники не устанавливается: чтобы знать его на первый день, период начинается раньше.
    private const int RATE_MARGIN_DAYS = 15;

    private readonly JanusBudgetContext _context;
    private readonly ExchangeClient _exchange;
    private readonly RatesClient _rates;
    private readonly QuoteUpdateOptions _options;
    private readonly TimeProvider _timeProvider;

    public PriceHistory(
        JanusBudgetContext context,
        ExchangeClient exchange,
        RatesClient rates,
        IOptions<QuoteUpdateOptions> options,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(exchange);
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _context = context;
        _exchange = exchange;
        _rates = rates;
        _options = options.Value;
        _timeProvider = timeProvider;
    }

    // Возвращает бумаги, у которых загружены не все нужные дни.
    public async IAsyncEnumerable<PriceHistoryGap> FindGapsAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        DateOnly yesterday = MoscowTime.GetToday(_timeProvider).AddDays(-1);

        // Бумаги проданы полностью, только если их нет ни на одном счёте.
        var needs = await _context.Trades
            .GroupBy(trade => new { trade.SecurityId, trade.AccountId })
            .Select(group => new
            {
                group.Key.SecurityId,
                From = group.Min(trade => trade.Date),
                Till = group.Max(trade => trade.Date),
                Quantity = group.Sum(trade => trade.Kind == TradeKind.Buy ? (long)trade.Quantity : -(long)trade.Quantity),
            })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Guid[] ids = needs.Select(need => need.SecurityId).Distinct().ToArray();
        Dictionary<Guid, SecurityEntity> securities = await _context.Securities
            .AsNoTracking()
            .Where(security => ids.Contains(security.Id))
            .ToDictionaryAsync(security => security.Id, cancellationToken)
            .ConfigureAwait(false);
        IEnumerable<PriceHistoryGap> gaps = needs
            .GroupBy(need => need.SecurityId)
            .Select(group => new
            {
                SecurityId = group.Key,
                From = group.Min(need => need.From).AddDays(-BudgetLimits.PRICE_HISTORY_LEAD_DAYS),
                Till = group.Max(need => need.Quantity > 0 || need.Till > yesterday ? yesterday : need.Till),
            })
            .Select(need => new PriceHistoryGap(
                need.SecurityId,
                need.From,
                need.Till,
                IsNew: securities[need.SecurityId].HistoryFrom is not { } from || from > need.From))
            .Where(gap => gap.From <= gap.Till && (gap.IsNew || !(securities[gap.SecurityId].HistoryTill >= gap.Till)));
        foreach (PriceHistoryGap gap in gaps)
        {
            yield return gap;
        }
    }

    public async Task FillAsync(PriceHistoryGap gap, CancellationToken cancellationToken)
    {
        SecurityEntity security = await _context.Securities
            .FirstAsync(security => security.Id == gap.SecurityId, cancellationToken)
            .ConfigureAwait(false);

        // Дни до загруженного промежутка: появилась более ранняя сделка.
        if (security.HistoryFrom is { } loadedFrom && loadedFrom > gap.From)
        {
            await LoadAsync(security, gap.From, loadedFrom.AddDays(-1), cancellationToken).ConfigureAwait(false);
        }

        DateOnly next = security.HistoryTill?.AddDays(1) ?? security.HistoryFrom ?? gap.From;
        DateOnly? last = next <= gap.Till ? await LoadAsync(security, next, gap.Till, cancellationToken).ConfigureAwait(false) : null;

        // Итоги дня появляются в истории не сразу, поэтому загруженными считаются дни до последней полученной цены.
        security.HistoryFrom = security.HistoryFrom is { } known && known < gap.From ? known : gap.From;
        security.HistoryTill = last ?? security.HistoryTill;
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    // Возвращает последний день, за который есть цена.
    private async Task<DateOnly?> LoadAsync(SecurityEntity security, DateOnly from, DateOnly till, CancellationToken cancellationToken)
    {
        ClosePrice[] closes = await _exchange.GetHistoryAsync(security.Kind, security.Code, from, till, cancellationToken)
            .Where(close => _options.HistoryBoards.Contains(close.Board))
            .GroupBy(close => close.Date)
            .Select(day => day.MinBy(close => Array.IndexOf(_options.HistoryBoards, close.Board))!)
            .OrderBy(close => close.Date)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, SortedList<DateOnly, decimal>> rates = await GetRatesAsync(security.Kind, closes, cancellationToken).ConfigureAwait(false);
        foreach (ClosePrice close in closes)
        {
            decimal rate = rates.TryGetValue(close.FaceCurrency, out SortedList<DateOnly, decimal>? days) ? FindRate(days, close.Date) : 1;
            _context.SecurityPrices.Add(new SecurityPriceEntity()
            {
                SecurityId = security.Id,
                Date = close.Date,
                Price = Convert(close.Price),
                Open = Convert(close.Open),
                High = Convert(close.High),
                Low = Convert(close.Low),
                AccruedInterest = close.AccruedInterest,
            });

            decimal Convert(decimal price)
            {
                return RoublePrice.Convert(security.Kind, price, close.FaceValue, rate);
            }
        }

        return closes.LastOrDefault()?.Date;
    }

    private async Task<Dictionary<string, SortedList<DateOnly, decimal>>> GetRatesAsync(
        SecurityKind kind,
        ClosePrice[] closes,
        CancellationToken cancellationToken)
    {
        string[] currencies = closes
            .Select(close => close.FaceCurrency)
            .Distinct()
            .Where(currency => RoublePrice.NeedsRate(kind, currency))
            .ToArray();
        if (currencies.Length == 0)
        {
            return [];
        }

        CurrencyRate[] latest = await _rates.GetLatestAsync(cancellationToken).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<string, SortedList<DateOnly, decimal>> rates = [];
        foreach (string currency in currencies)
        {
            string id = latest.First(rate => rate.Currency == currency).Id;
            rates.Add(
                currency,
                await _rates.GetHistoryAsync(id, closes[0].Date.AddDays(-RATE_MARGIN_DAYS), closes[^1].Date, cancellationToken).ConfigureAwait(false));
        }

        return rates;
    }

    // Курс действует, пока не установлен следующий.
    private static decimal FindRate(SortedList<DateOnly, decimal> rates, DateOnly date)
    {
        return rates.Last(rate => rate.Key <= date).Value;
    }
}
