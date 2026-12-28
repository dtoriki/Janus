using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;

namespace Janus.Api.Services;

/*
 * Одна бумага на одном счёте. Покупка увеличивает потраченное на сумму сделки с комиссией, а продажа уменьшает его
 * пропорционально доле проданных бумаг: средняя цена оставшихся не меняется.
 */
internal sealed class Position
{
    public SecurityEntity Security { get; }

    public long Quantity { get; private set; }

    public decimal Cost { get; private set; }

    // Часть потраченного, которая ушла на комиссии за покупку.
    public decimal Fees { get; private set; }

    public Position(SecurityEntity security)
    {
        ArgumentNullException.ThrowIfNull(security);

        Security = security;
    }

    // Возвращает прибыль от сделки. У покупки её нет.
    public decimal Apply(TradeEntity trade)
    {
        if (trade.Kind == TradeKind.Buy)
        {
            Quantity += trade.Quantity;
            Cost += trade.Amount + trade.Fee;
            Fees += trade.Fee;

            return 0;
        }

        decimal soldCost = GetSoldPart(Cost, trade.Quantity);
        Cost -= soldCost;
        Fees -= GetSoldPart(Fees, trade.Quantity);
        Quantity = Math.Max(0, Quantity - trade.Quantity);

        return trade.Amount - trade.Fee - soldCost;
    }

    // Порядок сделок одного дня неизвестен, поэтому сначала идут покупки: иначе купленное и проданное за день выглядело бы продажей без бумаг.
    public static IEnumerable<TradeEntity> Order(IEnumerable<TradeEntity> trades)
    {
        return trades
            .OrderBy(trade => trade.Date)
            .ThenBy(trade => trade.Kind == TradeKind.Sell)
            .ThenBy(trade => trade.CreatedAtUtc)
            .ThenBy(trade => trade.Id);
    }

    // Проверяет, что ни в один день не продано больше бумаг, чем было. Все сделки относятся к одной бумаге одного счёта.
    public static bool IsEnough(IEnumerable<TradeEntity> trades)
    {
        long quantity = 0;
        foreach (TradeEntity trade in Order(trades))
        {
            quantity += trade.Kind == TradeKind.Buy ? trade.Quantity : -trade.Quantity;
            if (quantity < 0)
            {
                return false;
            }
        }

        return true;
    }

    private decimal GetSoldPart(decimal amount, int quantity)
    {
        return quantity >= Quantity ? amount : decimal.Round(amount * quantity / Quantity, BudgetLimits.AMOUNT_SCALE);
    }
}
