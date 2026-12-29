using Janus.Api.Resources;
using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Накопительный счёт: условия начисления процентов. Деньги на нём входят в общий остаток, а выплаченные проценты — обычный доход.
 * Выплаты и их итоговые ставки берутся из строк выписок.
 */
internal sealed class SavingsAccountKind : IAccountKind
{
    // Часть описания, которая есть у любой выплаты. Точно её узнаёт AlfaBankStatement.
    private const string INTEREST_TEXT = "процентов";

    private readonly JanusBudgetContext _context;

    public SavingsAccountKind(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    public async Task<Func<AccountDetails, AccountDetails>> LoadAsync(Guid userId, DateOnly on, CancellationToken cancellationToken)
    {
        IQueryable<Guid> accountIds = _context.Accounts.Where(account => account.UserId == userId).Select(account => account.Id);
        Dictionary<Guid, SavingsAccountEntity> savings = await _context.SavingsAccounts
            .AsNoTracking()
            .Where(entity => accountIds.Contains(entity.Id))
            .ToDictionaryAsync(entity => entity.Id, cancellationToken)
            .ConfigureAwait(false);

        // Остаток нужен за каждый день месяца, поэтому изменения читаются целиком.
        Dictionary<Guid, BalanceChange[]> changes = [];
        Dictionary<Guid, List<InterestPayment>> payments = [];
        foreach (Guid id in savings.Keys)
        {
            IQueryable<OperationEntity> operations = _context.Operations
                .AsNoTracking()
                .Where(operation => operation.UserId == userId && operation.Date <= on);
            BalanceChange[] days = await BalanceChange.SumByDay(BalanceChange.Select(operations, id))
                .ToArrayAsync(cancellationToken)
                .ConfigureAwait(false);
            changes.Add(id, days);
            payments.Add(id, []);
        }

        IAsyncEnumerable<StatementRowEntity> rows = _context.StatementRows
            .AsNoTracking()
            .Where(row => row.UserId == userId
                && savings.Keys.Contains(row.AccountId)
                && row.Kind == OperationKind.Income
                && row.Date <= on
                && row.Description!.Contains(INTEREST_TEXT))
            .OrderBy(row => row.Date)
            .AsAsyncEnumerable();
        await foreach (StatementRowEntity row in rows.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if (AlfaBankStatement.FindInterest(row.Description) is { } interest)
            {
                payments[row.AccountId].Add(new InterestPayment(interest.Month ?? GetMonth(row.Date), row.Date, row.Amount, interest.Rate));
            }
        }

        return account => savings.TryGetValue(account.Id, out SavingsAccountEntity? entity)
            ? CreateDetails(account, entity, changes[account.Id], payments[account.Id], GetMonth(on))
            : account;
    }

    // Переводы на накопительный счёт и с него — перемещение своих денег, отдельно в отчёте они не показываются.
    public Task<AccountKindFlow> GetFlowAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        return Task.FromResult(new AccountKindFlow(AccountKinds.SAVINGS, 0, 0));
    }

    public string? Validate(SaveAccountRequest request)
    {
        if (request is not SaveSavingsAccountRequest savings)
        {
            return null;
        }

        if (!Enum.IsDefined(savings.Basis) || !IsRateValid(savings.Rate) || !IsRateValid(savings.BaseRate) || savings.Rate == 0)
        {
            return ApiTexts.SAVINGS_RATE_INVALID;
        }

        // Предел делит деньги на две части, поэтому без обеих ставок он не имеет смысла.
        bool hasLimit = savings.RateLimit is not null;
        bool isLimitValid = savings.RateLimit is null or > 0 && BudgetWriter.IsAmountValid(savings.RateLimit ?? 0);

        return isLimitValid && hasLimit == savings.BaseRate is not null && (!hasLimit || savings.Rate is not null)
            ? null
            : ApiTexts.SAVINGS_LIMIT_INVALID;
    }

    // Способ начисления банк задаёт при открытии счёта, поэтому у накопительного счёта он не меняется.
    public async Task<string?> ValidateChangeAsync(Guid userId, Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        bool isBasisChanged = request is SaveSavingsAccountRequest savings
            && await _context.SavingsAccounts
                .AnyAsync(entity => entity.Id == accountId
                    && entity.Basis != savings.Basis
                    && _context.Accounts.Any(account => account.Id == accountId && account.UserId == userId), cancellationToken)
                .ConfigureAwait(false);

        return isBasisChanged ? ApiTexts.SAVINGS_BASIS_FIXED : null;
    }

    public async Task ApplyAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        SavingsAccountEntity? entity = await _context.SavingsAccounts
            .FirstOrDefaultAsync(savings => savings.Id == accountId, cancellationToken)
            .ConfigureAwait(false);

        if (request is not SaveSavingsAccountRequest savings)
        {
            if (entity is not null)
            {
                _context.SavingsAccounts.Remove(entity);
            }

            return;
        }

        if (entity is null)
        {
            entity = new SavingsAccountEntity() { Id = accountId };
            _context.SavingsAccounts.Add(entity);
        }

        entity.Basis = savings.Basis;
        entity.Rate = savings.Rate;
        entity.RateLimit = savings.RateLimit;
        entity.BaseRate = savings.BaseRate;
    }

    private static SavingsAccountDetails CreateDetails(
        AccountDetails account,
        SavingsAccountEntity savings,
        BalanceChange[] changes,
        List<InterestPayment> payments,
        DateOnly month)
    {
        decimal? rate = savings.Rate ?? payments.FindLast(payment => payment.Rate is not null)?.Rate;
        bool isPaid = payments.Exists(payment => payment.Month == month);

        return new SavingsAccountDetails(account)
        {
            Basis = savings.Basis,
            Rate = savings.Rate,
            RateLimit = savings.RateLimit,
            BaseRate = savings.BaseRate,
            LastPayment = payments.LastOrDefault(),
            InterestTotal = payments.Sum(payment => payment.Amount),
            CurrentRate = rate,
            ExpectedInterest = rate is null || isPaid
                ? null
                : SavingsInterest.Calculate(savings.Basis, account.OpeningBalance, changes, month, rate.Value, savings.RateLimit, savings.BaseRate),
        };
    }

    private static bool IsRateValid(decimal? rate)
    {
        return rate is null or (>= 0 and <= BudgetLimits.RATE_MAX) && decimal.Round(rate ?? 0, BudgetLimits.RATE_SCALE) == (rate ?? 0);
    }

    private static DateOnly GetMonth(DateOnly date)
    {
        return new DateOnly(date.Year, date.Month, 1);
    }
}
