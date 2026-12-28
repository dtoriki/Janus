using Janus.Api.Resources;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Кредитный счёт: лимит и беспроцентный период. На счёте лежат деньги банка, поэтому в общий остаток он не входит.
 */
internal sealed class CreditAccountKind : IAccountKind
{
    private readonly JanusBudgetContext _context;

    public CreditAccountKind(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public IQueryable<AccountEntity> SelectOwnMoney(IQueryable<AccountEntity> accounts)
    {
        return accounts.Where(account => !_context.CreditAccounts.Any(credit => credit.Id == account.Id));
    }

    public async Task<Func<AccountDetails, AccountDetails>> LoadAsync(Guid userId, DateOnly on, CancellationToken cancellationToken)
    {
        IQueryable<Guid> accountIds = _context.Accounts.Where(account => account.UserId == userId).Select(account => account.Id);
        Dictionary<Guid, CreditAccountEntity> credits = await _context.CreditAccounts
            .AsNoTracking()
            .Where(credit => accountIds.Contains(credit.Id))
            .ToDictionaryAsync(credit => credit.Id, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, BalanceChange[]> changes = [];
        foreach (Guid id in credits.Keys)
        {
            IQueryable<OperationEntity> operations = _context.Operations
                .AsNoTracking()
                .Where(operation => operation.UserId == userId && operation.Date <= on);
            BalanceChange[] days = await BalanceChange.SumByDay(BalanceChange.Select(operations, id))
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);
            changes.Add(id, days);
        }

        return account => credits.TryGetValue(account.Id, out CreditAccountEntity? credit)
            ? CreateDetails(account, credit, FindDebtStart(account.OpeningBalance, changes[account.Id]))
            : account;
    }

    /*
     * Покупка в кредит сразу и приход, и расход: деньги дал банк. Поэтому доходы, расходы и движение по кредитным счетам
     * вместе дают изменение своих денег. Переводы между кредитными счетами его не меняют.
     */
    public async Task<AccountKindFlow> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        IQueryable<Guid> creditIds = _context.CreditAccounts.Select(credit => credit.Id);
        Dictionary<bool, decimal> sums = await _context.Operations
            .AsNoTracking()
            .Where(operation => operation.UserId == userId && operation.Date >= from && operation.Date <= to)
            .Select(operation => new
            {
                operation.Amount,
                operation.Kind,
                IsFromCredit = creditIds.Contains(operation.AccountId),
                IsToCredit = operation.TargetAccountId != null && creditIds.Contains(operation.TargetAccountId.Value),
            })
            .Where(operation => operation.IsFromCredit != operation.IsToCredit)
            .GroupBy(operation => operation.IsToCredit || operation.Kind == OperationKind.Income)
            .Select(group => new { IsRepayment = group.Key, Amount = group.Sum(operation => operation.Amount) })
            .ToDictionaryAsync(group => group.IsRepayment, group => group.Amount, cancellationToken)
            .ConfigureAwait(false);

        return new AccountKindFlow(AccountKinds.CREDIT, sums.GetValueOrDefault(false), sums.GetValueOrDefault(true));
    }

    public string? Validate(SaveAccountRequest request)
    {
        if (request is not SaveCreditAccountRequest credit)
        {
            return null;
        }

        if (credit.Limit <= 0 || !BudgetWriter.IsAmountValid(credit.Limit))
        {
            return ApiTexts.CREDIT_LIMIT_INVALID;
        }

        if (credit.GraceDays is < 1 or > BudgetLimits.GRACE_MAX_DAYS)
        {
            return ApiTexts.GRACE_PERIOD_INVALID;
        }

        return credit.GraceEndsOn is not null && credit.Today == default ? ApiTexts.DATE_REQUIRED : null;
    }

    public async Task ApplyAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        CreditAccountEntity? entity = await _context.CreditAccounts
            .FirstOrDefaultAsync(credit => credit.Id == accountId, cancellationToken)
            .ConfigureAwait(false);

        if (request is not SaveCreditAccountRequest credit)
        {
            if (entity is not null)
            {
                _context.CreditAccounts.Remove(entity);
            }

            return;
        }

        if (entity is null)
        {
            entity = new CreditAccountEntity() { Id = accountId };
            _context.CreditAccounts.Add(entity);
        }

        entity.Limit = credit.Limit;
        entity.GraceDays = credit.GraceDays;
        entity.GraceEndsOn = credit.GraceEndsOn;
        entity.GraceEndSetOn = credit.GraceEndsOn is null ? null : credit.Today;
    }

    private static CreditAccountDetails CreateDetails(AccountDetails account, CreditAccountEntity credit, DateOnly? debtSince)
    {
        // Указанный день относится к долгу, который был, когда его указали. Новому долгу он не подходит.
        bool isManual = account.Balance < 0 && credit.GraceEndsOn is not null && (debtSince is null || debtSince <= credit.GraceEndSetOn);
        DateOnly? calculated = debtSince is not null && credit.GraceDays is not null
            ? GracePeriod.GetEnd(debtSince.Value, credit.GraceDays.Value)
            : null;

        return new CreditAccountDetails(account)
        {
            Limit = credit.Limit,
            GraceDays = credit.GraceDays,
            DebtSince = debtSince,
            GraceEndsOn = isManual ? credit.GraceEndsOn : calculated,
            IsGraceEndManual = isManual,
        };
    }

    /*
     * Беспроцентный период один на весь долг: он начинается, когда остаток на конец дня стал отрицательным,
     * и заканчивается с полным погашением. Когда появился долг, который был до первой операции, неизвестно.
     */
    private static DateOnly? FindDebtStart(decimal openingBalance, BalanceChange[] changes)
    {
        decimal balance = openingBalance;
        DateOnly? debtSince = null;
        foreach (BalanceChange change in changes)
        {
            bool hadDebt = balance < 0;
            balance += change.Amount;

            if (balance >= 0)
            {
                debtSince = null;
            }
            else if (!hadDebt)
            {
                debtSince = change.Date;
            }
        }

        return debtSince;
    }
}
