using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Долг, который нужно вернуть, пока не начались проценты. Плановые операции его уже изменили:
 * запланированное погашение вычтено, запланированная покупка прибавлена.
 */
internal sealed record CreditRepayment(string AccountName, DateOnly DueOn, decimal Amount)
{
    // Возвращает долги, чей последний день без процентов уже прошёл или наступит не позже указанного.
    public static CreditRepayment[] Create(
        IReadOnlyList<AccountDetails> accounts,
        IReadOnlyList<OperationDetails> operations,
        DateOnly today,
        DateOnly until)
    {
        return accounts
            .OfType<CreditAccountDetails>()
            .Where(account => account.Balance < 0 && account.GraceEndsOn <= until)
            .Select(account => new CreditRepayment(
                account.Name,
                account.GraceEndsOn!.Value,
                -account.Balance - GetPlannedChange(account.Id, operations, today, account.GraceEndsOn.Value)))
            .Where(repayment => repayment.Amount > 0)
            .OrderBy(repayment => repayment.DueOn)
            .ToArray();
    }

    private static decimal GetPlannedChange(Guid accountId, IReadOnlyList<OperationDetails> operations, DateOnly today, DateOnly dueOn)
    {
        return operations
            .Where(operation => operation.Date > today
                && operation.Date <= dueOn
                && (operation.AccountId == accountId || operation.TargetAccountId == accountId))
            .Sum(operation => AccountOperations.GetChange(operation, accountId));
    }
}
