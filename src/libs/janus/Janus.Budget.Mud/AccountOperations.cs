using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Операции глазами одного счёта: перевод увеличивает остаток счёта, на который сделан, и уменьшает остаток исходного.
 */
internal static class AccountOperations
{
    // Возвращает изменение остатка счёта.
    public static decimal GetChange(OperationDetails operation, Guid accountId)
    {
        return operation.Kind == OperationKind.Income || operation.TargetAccountId == accountId ? operation.Amount : -operation.Amount;
    }

    // Заменяет переводы доходами и расходами счёта, остальные операции не меняет.
    public static OperationDetails[] Project(IReadOnlyList<OperationDetails> operations, Guid accountId)
    {
        return operations
            .Select(operation => operation.Kind == OperationKind.Transfer
                ? operation with { Kind = GetChange(operation, accountId) > 0 ? OperationKind.Income : OperationKind.Expense }
                : operation)
            .ToArray();
    }

    /*
     * Оставляет операции, которые меняют свои деньги. Перевод на счёт, где деньги не свои, становится расходом,
     * перевод с него — доходом, а операции самих таких счетов пропускаются.
     */
    public static OperationDetails[] ProjectOwn(IReadOnlyList<OperationDetails> operations, IReadOnlyList<AccountDetails> accounts)
    {
        HashSet<Guid> foreignIds = accounts.Where(account => !account.IsOwnMoney).Select(account => account.Id).ToHashSet();

        return operations
            .Where(operation => operation.Kind == OperationKind.Transfer || !foreignIds.Contains(operation.AccountId))
            .Select(operation => operation.Kind == OperationKind.Transfer
                ? operation with { Kind = GetOwnKind(foreignIds.Contains(operation.AccountId), foreignIds.Contains(operation.TargetAccountId!.Value)) }
                : operation)
            .ToArray();
    }

    private static OperationKind GetOwnKind(bool isFromForeign, bool isToForeign)
    {
        if (isFromForeign == isToForeign)
        {
            return OperationKind.Transfer;
        }

        return isToForeign ? OperationKind.Expense : OperationKind.Income;
    }
}
