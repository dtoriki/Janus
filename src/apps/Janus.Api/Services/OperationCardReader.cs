using System.Runtime.CompilerServices;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Собирает всё, что известно об одной операции: счета с остатками, строки выписок и кредитные счета, на которые она могла уйти.
 * Время операции банк не сообщает, поэтому внутри дня порядок тот же, что и в списке.
 */
internal sealed class OperationCardReader
{
    private readonly JanusBudgetContext _context;
    private readonly BudgetReader _reader;
    private readonly RepaymentContracts _contracts;

    public OperationCardReader(JanusBudgetContext context, BudgetReader reader, RepaymentContracts contracts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(contracts);

        _context = context;
        _reader = reader;
        _contracts = contracts;
    }

    // Возвращает null, если операции у пользователя нет.
    public async Task<OperationCard?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        OperationEntity? operation = await _context.Operations
            .AsNoTracking()
            .Include(operation => operation.Category)
            .FirstOrDefaultAsync(operation => operation.Id == id && operation.UserId == userId, cancellationToken)
            .ConfigureAwait(false);
        if (operation is null)
        {
            return null;
        }

        StatementRecord[] records = await GetRecordsAsync(operation, cancellationToken).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        Guid? recordAccountId = records.Select(record => (Guid?)record.AccountId).FirstOrDefault();
        Bank? bank = await _context.Accounts
            .Where(account => account.Id == recordAccountId)
            .Select(account => account.Bank)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        Func<OperationDetails, OperationDetails> extend = await _reader.LoadOperationsAsync(userId, cancellationToken).ConfigureAwait(false);

        return new OperationCard(
            extend(new OperationDetails(
                operation.Id,
                operation.Kind,
                operation.Date,
                operation.Amount,
                operation.AccountId,
                operation.TargetAccountId,
                operation.Category?.Name,
                operation.Mcc,
                operation.Title,
                operation.ExternalAccountNumber,
                operation.IsTrade)),
            operation.CreatedAtUtc,
            await GetBalanceAsync(operation, operation.AccountId, cancellationToken).ConfigureAwait(false),
            operation.TargetAccountId is { } targetId ? await GetBalanceAsync(operation, targetId, cancellationToken).ConfigureAwait(false) : null,
            records,
            bank,
            operation.IsPending,
            await _contracts.FindAsync(operation, cancellationToken).ConfigureAwait(false),
            await GetCandidatesAsync(operation).ToArrayAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<BalanceStep> GetBalanceAsync(OperationEntity operation, Guid accountId, CancellationToken cancellationToken)
    {
        decimal balance = await _reader.GetAccountBalanceAsync(operation.UserId, accountId, operation.Date.AddDays(-1), cancellationToken).ConfigureAwait(false) ?? 0;
        var day = await _context.Operations
            .Where(other => other.UserId == operation.UserId
                && other.Date == operation.Date
                && (other.AccountId == accountId || other.TargetAccountId == accountId))
            .OrderBy(other => other.CreatedAtUtc)
            .ThenBy(other => other.Id)
            .Select(other => new
            {
                other.Id,
                Change = other.Kind == OperationKind.Income || other.TargetAccountId == accountId ? other.Amount : -other.Amount,
            })
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        decimal before = balance + day.TakeWhile(other => other.Id != operation.Id).Sum(other => other.Change);

        return new BalanceStep(before, before + day.Where(other => other.Id == operation.Id).Sum(other => other.Change));
    }

    // Сначала списание, затем поступление, затем записи о погашении.
    private async IAsyncEnumerable<StatementRecord> GetRecordsAsync(
        OperationEntity operation,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        RepaymentRecordEntity[] repayments = await _context.RepaymentRecords
            .AsNoTracking()
            .Where(record => record.OperationId == operation.Id)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        string[] keys = [.. new[] { operation.ImportKey, operation.TargetImportKey }.OfType<string>(), .. repayments.Select(record => record.ImportKey)];
        Dictionary<string, StatementRowEntity> rows = await _context.StatementRows
            .AsNoTracking()
            .Where(row => row.UserId == operation.UserId && keys.Contains(row.ImportKey))
            .ToDictionaryAsync(row => row.ImportKey, cancellationToken)
            .ConfigureAwait(false);

        if (operation.ImportKey is not null)
        {
            OperationKind kind = operation.Kind == OperationKind.Transfer ? OperationKind.Expense : operation.Kind;

            yield return CreateRecord(operation.ImportKey, new StatementRecord(operation.AccountId, kind, operation.Date, operation.Amount));
        }

        if (operation.TargetImportKey is not null)
        {
            yield return CreateRecord(
                operation.TargetImportKey,
                new StatementRecord(operation.TargetAccountId ?? operation.AccountId, OperationKind.Income, operation.Date, operation.Amount));
        }

        // Запись о погашении относится к кредитному счёту, на который сделан перевод.
        IEnumerable<StatementRecord> repaymentRecords = repayments
            .Select(repayment => CreateRecord(
                repayment.ImportKey,
                new StatementRecord(operation.TargetAccountId ?? operation.AccountId, OperationKind.Expense, operation.Date, repayment.Amount)))
            .OrderBy(record => record.Date);
        foreach (StatementRecord record in repaymentRecords)
        {
            yield return record;
        }

        StatementRecord CreateRecord(string key, StatementRecord known)
        {
            return rows.TryGetValue(key, out StatementRowEntity? row) ? CreateFromRow(row) : known;
        }
    }

    /*
     * Ищет кредитные счета, на которые в тот же день пришла такая же сумма. Покупку, перевод по номеру счёта
     * и расход с категорией пользователь или банк уже объяснили.
     */
    private IAsyncEnumerable<RepaymentCandidate> GetCandidatesAsync(OperationEntity operation)
    {
        bool isUnclear = operation is
        {
            Kind: OperationKind.Expense,
            ImportKey: not null,
            IsPending: false,
            Mcc: null,
            CategoryId: null,
            ExternalAccountNumber: null,
            IsTrade: false,
        };
        if (!isUnclear)
        {
            return AsyncEnumerable.Empty<RepaymentCandidate>();
        }

        return _context.Operations
            .Where(income => income.UserId == operation.UserId
                && income.Kind == OperationKind.Income
                && income.Date == operation.Date
                && income.Amount == operation.Amount
                && income.AccountId != operation.AccountId
                && income.ImportKey != null
                && income.Mcc == null
                && !income.IsPending
                && _context.CreditAccounts.Any(credit => credit.Id == income.AccountId))
            .OrderBy(income => income.Id)
            .Select(income => new
            {
                income.AccountId,
                ContractNumber = _context.StatementRows
                    .Where(row => row.UserId == income.UserId && row.ImportKey == income.ImportKey)
                    .Select(row => row.ContractNumber)
                    .FirstOrDefault(),
            })
            .AsAsyncEnumerable()
            .DistinctBy(income => income.AccountId)
            .Select(income => new RepaymentCandidate(income.AccountId, income.ContractNumber));
    }

    private static StatementRecord CreateFromRow(StatementRowEntity row)
    {
        return new StatementRecord(row.AccountId, row.Kind, row.Date, row.Amount)
        {
            IsComplete = true,
            PostedOn = row.PostedOn,
            AccountName = row.AccountName,
            AccountNumber = row.AccountNumber,
            Currency = row.Currency,
            CardName = row.CardName,
            CardNumber = row.CardNumber,
            Status = row.Status,
            Category = row.Category,
            Mcc = row.Mcc,
            Cashback = row.Cashback,
            CashbackUnit = row.CashbackUnit,
            Comment = row.Comment,
            Description = row.Description,
            ContractNumber = row.ContractNumber,
            ContractDate = row.ContractDate,
        };
    }
}
