using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

// Считает, хватает ли на сделку свободных денег брокерского счёта.
internal static class TradeFunds
{
    // Возвращает недостающую сумму или 0. Для новой сделки previous равен null, у изменяемой её прежние суммы уже вошли в остаток.
    public static decimal GetShortage(
        decimal balance,
        TradeDetails? previous,
        TradeKind kind,
        decimal amount,
        decimal fee,
        bool affectsMoney)
    {
        decimal change = GetChange(kind, amount, fee, affectsMoney);
        if (previous is not null)
        {
            change -= GetChange(previous.Kind, previous.Amount, previous.Fee, previous.AffectsMoney);
        }

        // Денег может не хватать и без этой сделки. Если она их не уменьшает, предупреждать о ней не нужно.
        return change < 0 ? Math.Max(0, -(balance + change)) : 0;
    }

    private static decimal GetChange(TradeKind kind, decimal amount, decimal fee, bool affectsMoney)
    {
        if (!affectsMoney)
        {
            return 0;
        }

        return kind == TradeKind.Buy ? -amount - fee : amount - fee;
    }
}
