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
}
