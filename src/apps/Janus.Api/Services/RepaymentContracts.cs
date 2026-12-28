using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Помнит, долг какого кредитного счёта погашают по договору. Номер договора банк пишет в описании, а счёт для него
 * один раз указывает пользователь, когда называет операцию погашением. Последний выбор заменяет прежний.
 */
internal sealed class RepaymentContracts
{
    private readonly JanusBudgetContext _context;

    public RepaymentContracts(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    // Записывает выбор в контекст. Если второй счёт не кредитный или договор в операции не назван, ничего не меняет.
    public async Task RememberAsync(OperationEntity operation, Guid cardId, CancellationToken cancellationToken)
    {
        if (!await _context.CreditAccounts.AnyAsync(credit => credit.Id == cardId, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        string[] numbers = await GetNumbers(operation).ToArrayAsync(cancellationToken).ConfigureAwait(false);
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

            contract.AccountId = cardId;
        }
    }

    // Возвращает счёт, указанный для договора этой операции, или null.
    public Task<Guid?> FindAsync(OperationEntity operation, CancellationToken cancellationToken)
    {
        IQueryable<string> numbers = GetNumbers(operation);

        return _context.ContractAccounts
            .Where(contract => contract.UserId == operation.UserId && numbers.Contains(contract.ContractNumber))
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

    private IQueryable<string> GetNumbers(OperationEntity operation)
    {
        return _context.StatementRows
            .Where(row => row.UserId == operation.UserId
                && row.ContractNumber != null
                && (row.ImportKey == operation.ImportKey || row.ImportKey == operation.TargetImportKey))
            .Select(row => row.ContractNumber!)
            .Distinct();
    }
}
