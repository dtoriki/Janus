using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;

namespace Janus.Api.Services;

// Изменение остатка за день.
internal sealed class BalanceChange
{
    public DateOnly Date { get; init; }

    public decimal Amount { get; init; }

    // Остаток одного счёта переводы меняют: входящий увеличивает, исходящий уменьшает.
    public static IQueryable<BalanceChange> Select(IQueryable<OperationEntity> operations, Guid accountId)
    {
        return operations
            .Where(operation => operation.AccountId == accountId || operation.TargetAccountId == accountId)
            .Select(operation => new BalanceChange()
            {
                Date = operation.Date,
                Amount = operation.Kind == OperationKind.Income || operation.TargetAccountId == accountId ? operation.Amount : -operation.Amount,
            });
    }

    // Складывает изменения одного дня. Дней без операций в результате нет.
    public static IQueryable<BalanceChange> SumByDay(IQueryable<BalanceChange> changes)
    {
        return changes
            .GroupBy(change => change.Date)
            .Select(group => new BalanceChange() { Date = group.Key, Amount = group.Sum(change => change.Amount) })
            .OrderBy(change => change.Date);
    }
}
