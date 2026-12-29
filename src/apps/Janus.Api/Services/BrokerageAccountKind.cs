using System.Runtime.CompilerServices;
using Janus.Api.Resources;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Брокерский счёт: свободные деньги и бумаги. Остаток счёта — только деньги, их меняют и операции, и сделки.
 * В общий остаток входит стоимость счёта целиком: и деньги, и бумаги.
 */
internal sealed class BrokerageAccountKind : IAccountKind
{
    private readonly JanusBudgetContext _context;
    private readonly Portfolio _portfolio;

    public BrokerageAccountKind(JanusBudgetContext context, Portfolio portfolio)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(portfolio);

        _context = context;
        _portfolio = portfolio;
    }

    // Операции уже посчитаны, остаются деньги сделок и сами бумаги.
    public async IAsyncEnumerable<decimal> GetAdditionsAsync(
        Guid userId,
        IReadOnlyList<DateOnly> days,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Массив нужен: стоимость бумаг читается следующими запросами, а деньги к ней прибавляются по дням.
        BalanceChange[] changes = await SumMoneyByDay(_context.Trades.Where(trade => trade.UserId == userId))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        decimal money = 0;
        int day = 0;
        int applied = 0;
        await foreach (decimal value in _portfolio.GetValuesAsync(userId, days, cancellationToken).ConfigureAwait(false))
        {
            for (; applied < changes.Length && changes[applied].Date <= days[day]; applied++)
            {
                money += changes[applied].Amount;
            }

            day++;

            yield return value + money;
        }
    }

    public async Task<Func<AccountDetails, AccountDetails>> LoadAsync(Guid userId, DateOnly on, CancellationToken cancellationToken)
    {
        IQueryable<Guid> accountIds = _context.Accounts.Where(account => account.UserId == userId).Select(account => account.Id);
        Guid[] ids = await _context.BrokerageAccounts
            .Where(brokerage => accountIds.Contains(brokerage.Id))
            .Select(brokerage => brokerage.Id)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (ids.Length == 0)
        {
            return account => account;
        }

        Dictionary<Guid, decimal> money = await GetMoneyTrades(userId)
            .Where(trade => trade.Date <= on)
            .GroupBy(trade => trade.AccountId)
            .Select(group => new
            {
                AccountId = group.Key,
                Amount = group.Sum(trade => trade.Kind == TradeKind.Buy ? -trade.Amount - trade.Fee : trade.Amount - trade.Fee),
            })
            .ToDictionaryAsync(group => group.AccountId, group => group.Amount, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, HoldingDetails[]> holdings = await _portfolio.GetHoldingsAsync(userId, on, cancellationToken).ConfigureAwait(false);

        SaleResult[] sales = await _portfolio.GetSalesAsync(userId, on, cancellationToken).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        BrokerageTotals totals = await BrokerageTotals.LoadAsync(_context, userId, on, sales, cancellationToken).ConfigureAwait(false);

        return account => ids.Contains(account.Id)
            ? totals.Apply(CreateDetails(account, money.GetValueOrDefault(account.Id), holdings.GetValueOrDefault(account.Id) ?? []))
            : account;
    }

    // Продажа — доход или убыток в свой день. Рост цены бумаг, которые ещё не проданы, доходом не считается.
    public IAsyncEnumerable<decimal> GetProfitsAsync(Guid userId, DateOnly from, DateOnly to, Guid? accountId, CancellationToken cancellationToken)
    {
        return _portfolio.GetSalesAsync(userId, to, cancellationToken, accountId)
            .Where(sale => sale.Date >= from)
            .Select(sale => sale.Profit);
    }

    // Это только переводы: доходы и расходы самого брокерского счёта входят в общие.
    public async Task<AccountKindFlow> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        IQueryable<OperationEntity> operations = _context.Operations
            .Where(operation => operation.UserId == userId
                && operation.Kind == OperationKind.Transfer
                && operation.Date >= from
                && operation.Date <= to);

        AccountKindFlow flow = await AccountKindMoney.GetFlowAsync(
            AccountKinds.BROKERAGE,
            operations,
            _context.BrokerageAccounts.Select(brokerage => brokerage.Id),
            cancellationToken).ConfigureAwait(false);

        return flow with { IsOwnMoney = true };
    }

    public string? Validate(SaveAccountRequest request)
    {
        return null;
    }

    // Сделки бывают только на брокерском счёте, поэтому с ними он не может стать другим.
    public async Task<string?> ValidateChangeAsync(Guid userId, Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        bool hasTrades = request is not SaveBrokerageAccountRequest
            && await _context.Trades.AnyAsync(trade => trade.AccountId == accountId && trade.UserId == userId, cancellationToken).ConfigureAwait(false);

        return hasTrades ? ApiTexts.ACCOUNT_HAS_TRADES : null;
    }

    public IAsyncEnumerable<BalanceChange> GetChangesAsync(Guid userId, Guid accountId, CancellationToken cancellationToken)
    {
        return SumMoneyByDay(_context.Trades.Where(trade => trade.UserId == userId && trade.AccountId == accountId)).AsAsyncEnumerable();
    }

    public Task<bool> HasAssetsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return _context.Trades
            .Where(trade => trade.AccountId == accountId)
            .GroupBy(trade => trade.SecurityId)
            .AnyAsync(group => group.Sum(trade => trade.Kind == TradeKind.Buy ? (long)trade.Quantity : -(long)trade.Quantity) != 0, cancellationToken);
    }

    public Task<bool> HasRecordsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return _context.Trades.AnyAsync(trade => trade.AccountId == accountId, cancellationToken);
    }

    public async Task ApplyAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        BrokerageAccountEntity? entity = await _context.BrokerageAccounts
            .FirstOrDefaultAsync(brokerage => brokerage.Id == accountId, cancellationToken)
            .ConfigureAwait(false);
        bool isBrokerage = request is SaveBrokerageAccountRequest;

        if (isBrokerage && entity is null)
        {
            _context.BrokerageAccounts.Add(new BrokerageAccountEntity() { Id = accountId });
        }
        else if (!isBrokerage && entity is not null)
        {
            _context.BrokerageAccounts.Remove(entity);
        }
    }

    private IQueryable<TradeEntity> GetMoneyTrades(Guid userId)
    {
        return _context.Trades.Where(trade => trade.UserId == userId && trade.AffectsMoney);
    }

    private static IQueryable<BalanceChange> SumMoneyByDay(IQueryable<TradeEntity> trades)
    {
        return trades
            .GroupBy(trade => trade.Date)
            .Select(group => new BalanceChange()
            {
                Date = group.Key,
                Amount = group.Sum(trade => !trade.AffectsMoney ? 0 : trade.Kind == TradeKind.Buy ? -trade.Amount - trade.Fee : trade.Amount - trade.Fee),
            })
            .OrderBy(change => change.Date);
    }

    private static BrokerageAccountDetails CreateDetails(AccountDetails account, decimal change, HoldingDetails[] holdings)
    {
        return new BrokerageAccountDetails(account)
        {
            Balance = account.Balance + change,
            SecuritiesValue = holdings.Sum(holding => holding.Value),
            SecuritiesCost = holdings.Sum(holding => holding.Cost),
            SecuritiesFees = holdings.Sum(holding => holding.Fees),
            DayChange = holdings.Sum(holding => holding.DayChange),
            PricedAt = holdings.Max(holding => holding.Security.PricedAt),
        };
    }
}
