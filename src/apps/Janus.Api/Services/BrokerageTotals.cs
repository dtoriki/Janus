using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Итоги брокерского счёта за всё время. Деньги за сделку бывают двух видов: их меняет сама сделка либо они загружены
 * из выписки операцией, а сделка записана без движения денег. Бумаги без денег считаются внесёнными, только если
 * в выписке нет денег за них.
 */
internal sealed class BrokerageTotals
{
    private sealed class MoneySum
    {
        public Guid AccountId { get; init; }

        public OperationKind Kind { get; init; }

        public bool IsTrade { get; init; }

        public bool IsExternal { get; init; }

        public decimal Amount { get; init; }
    }

    private sealed class TradeSum
    {
        public Guid AccountId { get; init; }

        public TradeKind Kind { get; init; }

        public decimal Amount { get; init; }
    }

    private readonly MoneySum[] _money;
    private readonly Dictionary<Guid, decimal> _received;
    private readonly TradeSum[] _trades;
    private readonly SaleResult[] _sales;

    private BrokerageTotals(MoneySum[] money, Dictionary<Guid, decimal> received, TradeSum[] trades, SaleResult[] sales)
    {
        _money = money;
        _received = received;
        _trades = trades;
        _sales = sales;
    }

    // Дополняет счёт, у которого уже заполнены свободные деньги и бумаги.
    public BrokerageAccountDetails Apply(BrokerageAccountDetails account)
    {
        decimal paid = SumMoney(account.Id, OperationKind.Expense, sum => sum.IsTrade);
        decimal gained = SumMoney(account.Id, OperationKind.Income, sum => sum.IsTrade);
        decimal bought = SumTrades(account.Id, TradeKind.Buy);
        decimal sold = SumTrades(account.Id, TradeKind.Sell);
        decimal income = SumMoney(account.Id, OperationKind.Income, sum => !sum.IsTrade && !sum.IsExternal);
        decimal expenses = SumMoney(account.Id, OperationKind.Expense, sum => !sum.IsTrade && !sum.IsExternal);

        return account with
        {
            Deposited = Math.Max(0, account.OpeningBalance)
                + _received.GetValueOrDefault(account.Id)
                + SumMoney(account.Id, OperationKind.Income, sum => sum.IsExternal)
                + Math.Max(0, bought - sold - Math.Max(0, paid - gained)),
            Withdrawn = Math.Max(0, -account.OpeningBalance)
                + SumMoney(account.Id, OperationKind.Transfer, _ => true)
                + SumMoney(account.Id, OperationKind.Expense, sum => sum.IsExternal)
                + Math.Max(0, sold - bought - Math.Max(0, gained - paid)),
            Earned = income
                - expenses
                + _sales.Where(sale => sale.AccountId == account.Id).Sum(sale => sale.Profit)
                + account.SecuritiesValue
                - account.SecuritiesCost,
            UnknownTrades = Math.Max(0, paid - bought) + Math.Max(0, gained - sold),
        };
    }

    public static async Task<BrokerageTotals> LoadAsync(
        JanusBudgetContext context,
        Guid userId,
        DateOnly on,
        SaleResult[] sales,
        CancellationToken cancellationToken)
    {
        IQueryable<OperationEntity> operations = context.Operations
            .Where(operation => operation.UserId == userId && operation.Date <= on);
        IQueryable<Guid> ids = context.BrokerageAccounts.Select(brokerage => brokerage.Id);

        MoneySum[] money = await operations
            .Where(operation => ids.Contains(operation.AccountId))
            .GroupBy(operation => new { operation.AccountId, operation.Kind, operation.IsTrade, IsExternal = operation.ExternalAccountNumber != null })
            .Select(group => new MoneySum()
            {
                AccountId = group.Key.AccountId,
                Kind = group.Key.Kind,
                IsTrade = group.Key.IsTrade,
                IsExternal = group.Key.IsExternal,
                Amount = group.Sum(operation => operation.Amount),
            })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, decimal> received = await operations
            .Where(operation => operation.TargetAccountId != null && ids.Contains(operation.TargetAccountId.Value))
            .GroupBy(operation => operation.TargetAccountId!.Value)
            .Select(group => new { AccountId = group.Key, Amount = group.Sum(operation => operation.Amount) })
            .ToDictionaryAsync(group => group.AccountId, group => group.Amount, cancellationToken)
            .ConfigureAwait(false);
        TradeSum[] trades = await context.Trades
            .Where(trade => trade.UserId == userId && trade.Date <= on && !trade.AffectsMoney)
            .GroupBy(trade => new { trade.AccountId, trade.Kind })
            .Select(group => new TradeSum() { AccountId = group.Key.AccountId, Kind = group.Key.Kind, Amount = group.Sum(trade => trade.Amount) })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return new BrokerageTotals(money, received, trades, sales);
    }

    private decimal SumMoney(Guid accountId, OperationKind kind, Func<MoneySum, bool> isIncluded)
    {
        return _money.Where(sum => sum.AccountId == accountId && sum.Kind == kind && isIncluded(sum)).Sum(sum => sum.Amount);
    }

    private decimal SumTrades(Guid accountId, TradeKind kind)
    {
        return _trades.Where(sum => sum.AccountId == accountId && sum.Kind == kind).Sum(sum => sum.Amount);
    }
}
