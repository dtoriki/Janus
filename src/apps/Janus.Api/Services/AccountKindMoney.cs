using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Движение денег между счетами одного вида и всеми остальными. Доход на таком счёте — это и доход, и уход денег на него,
 * а расход с него — и расход, и приход. Переводы между счетами одного вида не считаются.
 */
internal static class AccountKindMoney
{
    public static async Task<AccountKindFlow> GetFlowAsync(
        string kind,
        IQueryable<OperationEntity> operations,
        IQueryable<Guid> accountIds,
        CancellationToken cancellationToken)
    {
        Dictionary<bool, decimal> sums = await operations
            .Select(operation => new
            {
                operation.Amount,
                operation.Kind,
                IsFromKind = accountIds.Contains(operation.AccountId),
                IsToKind = operation.TargetAccountId != null && accountIds.Contains(operation.TargetAccountId.Value),
            })
            .Where(operation => operation.IsFromKind != operation.IsToKind)
            .GroupBy(operation => operation.IsToKind || operation.Kind == OperationKind.Income)
            .Select(group => new { IsIncoming = group.Key, Amount = group.Sum(operation => operation.Amount) })
            .ToDictionaryAsync(group => group.IsIncoming, group => group.Amount, cancellationToken)
            .ConfigureAwait(false);

        return new AccountKindFlow(kind, sums.GetValueOrDefault(false), sums.GetValueOrDefault(true));
    }
}
