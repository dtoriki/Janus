using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Проходит операции кредитных счетов по порядку и для каждой считает, сколько она добавила к долгу и сколько погасила.
 * Деньги сверх долга — свои. Внутри дня порядок тот же, что и в списке операций.
 */
internal sealed class CreditLedger
{
    private sealed class CreditOperation
    {
        public Guid Id { get; init; }

        public DateOnly Date { get; init; }

        public OperationKind Kind { get; init; }

        public decimal Amount { get; init; }

        public Guid AccountId { get; init; }

        public Guid? TargetAccountId { get; init; }
    }

    private readonly Dictionary<Guid, decimal> _openings;
    private readonly CreditOperation[] _operations;

    private CreditLedger(Dictionary<Guid, decimal> openings, CreditOperation[] operations)
    {
        _openings = openings;
        _operations = operations;
    }

    public static async Task<CreditLedger> LoadAsync(JanusBudgetContext context, Guid userId, DateOnly to, CancellationToken cancellationToken)
    {
        Dictionary<Guid, decimal> openings = await context.Accounts
            .Where(account => account.UserId == userId && context.CreditAccounts.Any(credit => credit.Id == account.Id))
            .ToDictionaryAsync(account => account.Id, account => account.OpeningBalance, cancellationToken)
            .ConfigureAwait(false);
        if (openings.Count == 0)
        {
            return new CreditLedger(openings, []);
        }

        Guid[] ids = openings.Keys.ToArray();
        CreditOperation[] operations = await context.Operations
            .Where(operation => operation.UserId == userId
                && operation.Date <= to
                && (ids.Contains(operation.AccountId) || (operation.TargetAccountId != null && ids.Contains(operation.TargetAccountId.Value))))
            .OrderBy(operation => operation.Date)
            .ThenBy(operation => operation.CreatedAtUtc)
            .ThenBy(operation => operation.Id)
            .Select(operation => new CreditOperation()
            {
                Id = operation.Id,
                Date = operation.Date,
                Kind = operation.Kind,
                Amount = operation.Amount,
                AccountId = operation.AccountId,
                TargetAccountId = operation.TargetAccountId,
            })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return new CreditLedger(openings, operations);
    }

    // Возвращает изменения долга от ранних операций к поздним.
    public IEnumerable<CreditStep> GetSteps()
    {
        Dictionary<Guid, decimal> balances = new(_openings);

        return _operations.Select(operation => Apply(balances, operation));
    }

    // Складывает свои деньги кредитных счетов в конце каждого дня. Дни идут по возрастанию.
    public decimal[] GetOwnMoney(IReadOnlyList<DateOnly> days)
    {
        Dictionary<Guid, decimal> balances = new(_openings);
        decimal[] sums = new decimal[days.Count];
        int next = 0;

        for (int index = 0; index < days.Count; index++)
        {
            for (; next < _operations.Length && _operations[next].Date <= days[index]; next++)
            {
                Apply(balances, _operations[next]);
            }

            sums[index] = balances.Values.Sum(balance => Math.Max(0, balance));
        }

        return sums;
    }

    private static CreditStep Apply(Dictionary<Guid, decimal> balances, CreditOperation operation)
    {
        decimal change = operation.Kind == OperationKind.Income ? operation.Amount : -operation.Amount;
        decimal debt = Move(balances, operation.AccountId, change);
        decimal targetDebt = operation.TargetAccountId is { } targetId ? Move(balances, targetId, operation.Amount) : 0;

        return new CreditStep(
            operation.Id,
            operation.Date,
            Math.Max(0, debt) + Math.Max(0, targetDebt),
            Math.Max(0, -debt) + Math.Max(0, -targetDebt));
    }

    // Меняет остаток и возвращает изменение долга. Для счёта, который не кредитный, это ноль.
    private static decimal Move(Dictionary<Guid, decimal> balances, Guid accountId, decimal change)
    {
        if (!balances.TryGetValue(accountId, out decimal before))
        {
            return 0;
        }

        balances[accountId] = before + change;

        return Math.Max(0, -before - change) - Math.Max(0, -before);
    }
}
