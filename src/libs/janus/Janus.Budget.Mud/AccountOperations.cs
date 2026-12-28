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
     * Оставляет операции, которые меняют свои деньги, с суммой этого изменения. Погашение долга становится расходом,
     * перевод денег банка на свой счёт — доходом, а покупка в кредит пропускается.
     */
    public static OperationDetails[] ProjectOwn(IReadOnlyList<OperationDetails> operations)
    {
        return operations
            .Select(operation => (Operation: operation, Change: GetOwnChange(operation)))
            .Where(pair => pair.Change != 0 || pair.Operation.Kind == OperationKind.Transfer)
            .Select(pair => pair.Change == 0
                ? pair.Operation
                : pair.Operation with { Kind = pair.Change > 0 ? OperationKind.Income : OperationKind.Expense, Amount = Math.Abs(pair.Change) })
            .ToArray();
    }

    // Долг меняет свои деньги в обратную сторону: взятое у банка прибавляется, погашенное вычитается.
    private static decimal GetOwnChange(OperationDetails operation)
    {
        decimal change = operation.Kind switch
        {
            OperationKind.Income => operation.Amount,
            OperationKind.Expense => -operation.Amount,
            _ => 0,
        };

        return change + operation.Borrowed - operation.Repaid;
    }
}
