using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Помнит, какому счёту пользователя принадлежит договор: кредитному, долг которого по нему погашают, или тому, с которого по нему приходят деньги.
 * Номер договора банк пишет в строке выписки, а счёт для него указывает пользователь: в окне операции или в настройках счёта. Последний выбор заменяет прежний.
 */
internal sealed class ContractAccounts
{
    private readonly JanusBudgetContext _context;

    public ContractAccounts(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    /*
     * Записывает выбор в контекст. Для перевода на кредитный счёт запоминает его, для поступления на другой счёт — тот, с которого пришли деньги.
     * Если договор в операции не назван, ничего не меняет.
     */
    public async Task RememberAsync(OperationEntity operation, Guid sourceId, Guid targetId, CancellationToken cancellationToken)
    {
        bool isRepayment = await _context.CreditAccounts.AnyAsync(credit => credit.Id == targetId, cancellationToken).ConfigureAwait(false);
        string[] numbers = await GetRows(operation)
            .Where(row => isRepayment || (row.Kind == OperationKind.Income && row.AccountId == targetId))
            .Select(row => row.ContractNumber!)
            .Distinct()
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (string number in numbers)
        {
            ContractAccountEntity? contract = await _context.ContractAccounts
                .FirstOrDefaultAsync(contract => contract.UserId == operation.UserId && contract.ContractNumber == number, cancellationToken)
                .ConfigureAwait(false);

            if (contract is null)
            {
                contract = new ContractAccountEntity() { UserId = operation.UserId, ContractNumber = number };
                _context.ContractAccounts.Add(contract);
            }

            contract.AccountId = isRepayment ? targetId : sourceId;
        }
    }

    // Проверяет, указан ли хотя бы один из договоров у другого счёта.
    public Task<bool> IsTakenAsync(Guid userId, Guid? accountId, IReadOnlyList<string> numbers, CancellationToken cancellationToken)
    {
        return _context.ContractAccounts
            .AnyAsync(contract => contract.UserId == userId && contract.AccountId != accountId && numbers.Contains(contract.ContractNumber), cancellationToken);
    }

    // Записывает в контекст договоры счёта вместо прежних.
    public async Task ReplaceAsync(Guid userId, Guid accountId, IReadOnlyList<string> numbers, CancellationToken cancellationToken)
    {
        ContractAccountEntity[] stored = await _context.ContractAccounts
            .Where(contract => contract.UserId == userId && contract.AccountId == accountId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        _context.ContractAccounts.RemoveRange(stored.Where(contract => !numbers.Contains(contract.ContractNumber)));
        _context.ContractAccounts.AddRange(numbers
            .Except(stored.Select(contract => contract.ContractNumber))
            .Select(number => new ContractAccountEntity() { UserId = userId, ContractNumber = number, AccountId = accountId }));
    }

    // Возвращает кредитный счёт, указанный для договора этой операции, или null.
    public Task<Guid?> FindCardAsync(OperationEntity operation, CancellationToken cancellationToken)
    {
        IQueryable<string> numbers = GetRows(operation).Select(row => row.ContractNumber!);

        return _context.ContractAccounts
            .Where(contract => contract.UserId == operation.UserId && numbers.Contains(contract.ContractNumber))
            .Where(contract => _context.CreditAccounts.Any(credit => credit.Id == contract.AccountId))
            .Select(contract => (Guid?)contract.AccountId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // Возвращает указанные пользователем счета по номерам договоров.
    public Task<Dictionary<string, AccountEntity>> LoadAsync(Guid userId, CancellationToken cancellationToken)
    {
        return _context.ContractAccounts
            .Where(contract => contract.UserId == userId)
            .Join(_context.Accounts, contract => contract.AccountId, account => account.Id, (contract, account) => new { contract.ContractNumber, Account = account })
            .ToDictionaryAsync(contract => contract.ContractNumber, contract => contract.Account, cancellationToken);
    }

    private IQueryable<StatementRowEntity> GetRows(OperationEntity operation)
    {
        return _context.StatementRows
            .Where(row => row.UserId == operation.UserId
                && row.ContractNumber != null
                && (row.ImportKey == operation.ImportKey || row.ImportKey == operation.TargetImportKey));
    }
}
