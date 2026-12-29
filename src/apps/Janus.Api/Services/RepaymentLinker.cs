using System.Runtime.CompilerServices;
using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Находит погашения, о которых говорят расходы кредитного счёта. Банк показывает погашение дважды:
 * деньги приходят на счёт, а затем списываются в счёт долга. Второе денег не меняет, поэтому присоединяется к первому.
 */
internal sealed class RepaymentLinker
{
    // Списание бывает на несколько дней позже поступления, например после выходных.
    private const int MAX_DELAY_DAYS = 3;

    private readonly JanusBudgetContext _context;

    public RepaymentLinker(JanusBudgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    /*
     * Присоединяет записи к погашениям счёта card. Поступление, которое ещё не стало переводом, становится им, если деньги пришли с source:
     * это видно по списанию с него, а для записи chosen так сказал пользователь. Остальные поступления остаются доходами.
     * Возвращает записи, для которых погашения не нашлось. Они не меняются.
     */
    public async Task<OperationEntity[]> JoinAsync(
        OperationEntity chosen,
        IEnumerable<OperationEntity> others,
        AccountEntity card,
        AccountEntity source,
        CancellationToken cancellationToken)
    {
        OperationEntity[] records = [chosen, .. others];
        List<Repayment> repayments = await FindRepaymentsAsync(records, card, cancellationToken).ToListAsync(cancellationToken).ConfigureAwait(false);
        (List<(OperationEntity Record, Repayment Repayment)> joined, List<OperationEntity> rest) = Match(records, repayments);

        await ConvertIncomesAsync(joined.Where(pair => !pair.Repayment.IsTransfer).ToArray(), chosen, source, cancellationToken).ConfigureAwait(false);

        foreach ((OperationEntity record, Repayment repayment) in joined)
        {
            Join(record, repayment.Operation, card);
        }

        return rest.ToArray();
    }

    /*
     * Присоединяет к переводам на счёт card записи о погашении. Запись узнаётся по словам банка, и тогда суммы должны сойтись полностью,
     * или по описанию, которое пользователь уже отметил. Возвращает присоединённые записи.
     */
    public async Task<OperationEntity[]> JoinKnownAsync(AccountEntity card, CancellationToken cancellationToken)
    {
        StatementRowEntity[] rows = await _context.StatementRows
            .Where(row => row.UserId == card.UserId && row.AccountId == card.Id && row.Mcc == null && row.Description != null)
            .AsNoTracking()
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> joinedKeys = await _context.RepaymentRecords
            .Where(record => record.UserId == card.UserId)
            .Select(record => record.ImportKey)
            .ToHashSetAsync(cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> chosen = rows
            .Where(row => joinedKeys.Contains(row.ImportKey) && !AlfaBankStatement.IsRepaymentRecord(row.Description))
            .Select(row => row.Description!)
            .ToHashSet();
        string[] keys = rows
            .Where(row => !joinedKeys.Contains(row.ImportKey) && (chosen.Contains(row.Description!) || AlfaBankStatement.IsRepaymentRecord(row.Description)))
            .Select(row => row.ImportKey)
            .ToArray();
        HashSet<string> chosenKeys = rows.Where(row => chosen.Contains(row.Description!)).Select(row => row.ImportKey).ToHashSet();
        OperationEntity[] records = await _context.Operations
            .Where(operation => operation.AccountId == card.Id
                && operation.Kind == OperationKind.Expense
                && !operation.IsPending
                && keys.Contains(operation.ImportKey!))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        records = records.Where(TransferLinker.IsUntouched).ToArray();
        if (records.Length == 0)
        {
            return [];
        }

        List<Repayment> repayments = await FindRepaymentsAsync(records, card, cancellationToken)
            .Where(repayment => repayment.IsTransfer)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        (List<(OperationEntity Record, Repayment Repayment)> joined, _) = Match(records, repayments);

        List<(OperationEntity Record, Repayment Repayment)> exact = joined
            .Where(pair => pair.Repayment.Rest == 0 || chosenKeys.Contains(pair.Record.ImportKey!))
            .ToList();
        OperationEntity[] others = records.Except(exact.Select(pair => pair.Record)).Where(record => !chosenKeys.Contains(record.ImportKey!)).ToArray();
        exact.AddRange(await FindSentAsync(others, card, cancellationToken).ToArrayAsync(cancellationToken).ConfigureAwait(false));
        foreach ((OperationEntity record, Repayment repayment) in exact)
        {
            Join(record, repayment.Operation, card);
        }

        return exact.Select(pair => pair.Record).ToArray();
    }

    // Находит погашение для каждой записи. Unmatched — записи, для которых его нет.
    private static (List<(OperationEntity Record, Repayment Repayment)> Joined, List<OperationEntity> Unmatched) Match(
        OperationEntity[] records,
        List<Repayment> repayments)
    {
        List<(OperationEntity Record, Repayment Repayment)> joined = [];
        List<OperationEntity> rest = [];

        // Сначала точные суммы: иначе часть большого погашения заняла бы запись о другом.
        foreach (OperationEntity record in records.OrderBy(record => record.Date))
        {
            if (Find(repayments, record, repayment => repayment.Rest == record.Amount) is { } repayment)
            {
                repayment.Rest = 0;
                joined.Add((record, repayment));
            }
            else
            {
                rest.Add(record);
            }
        }

        // Одно погашение банк может разделить на несколько записей. Обычный доход по части суммы не узнать, поэтому он не подходит.
        foreach (OperationEntity record in rest.ToArray())
        {
            if (Find(repayments, record, repayment => repayment.IsTransfer && repayment.Rest >= record.Amount) is { } repayment)
            {
                repayment.Rest -= record.Amount;
                joined.Add((record, repayment));
                rest.Remove(record);
            }
        }

        return (joined, rest);
    }

    /*
     * Делает погашением запись, рядом с которой поступления нет. Остатки, указанные при создании счетов, её уже учитывают,
     * поэтому для дней до создания пересчитываются начальные.
     */
    public static void Convert(OperationEntity record, AccountEntity card, AccountEntity source)
    {
        // Раньше запись уменьшала остаток счёта, а теперь увеличивает.
        decimal cardChange = OperationSides.GetOpeningChange(card, record.Date, -2 * record.Amount);
        decimal sourceChange = OperationSides.GetOpeningChange(source, record.Date, record.Amount);
        card.OpeningBalance += cardChange;
        source.OpeningBalance += sourceChange;

        (record.ImportKey, record.TargetImportKey) = (null, record.ImportKey);
        (record.OpeningChange, record.TargetOpeningChange) = (sourceChange, cardChange + (record.OpeningChange ?? 0));
        TransferLinker.SetTransfer(record, source.Id, card.Id);
    }

    private void Join(OperationEntity record, OperationEntity repayment, AccountEntity card)
    {
        decimal change = OperationSides.GetOpeningChange(card, record.Date, -record.Amount);
        card.OpeningBalance += change;

        _context.RepaymentRecords.Add(new RepaymentRecordEntity()
        {
            UserId = record.UserId,
            ImportKey = record.ImportKey!,
            OperationId = repayment.Id,
            Amount = record.Amount,
            AccountId = card.Id,
            OpeningChange = change + (record.OpeningChange ?? 0),
        });
        _context.Operations.Remove(record);
    }

    private async Task ConvertIncomesAsync(
        (OperationEntity Record, Repayment Repayment)[] joined,
        OperationEntity chosen,
        AccountEntity source,
        CancellationToken cancellationToken)
    {
        List<OperationEntity> payments = await TransferLinker
            .FindCandidates(_context, source, OperationKind.Expense)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<Repayment> incomes = [];

        // Запись, которую открыл пользователь, идёт первой: её списание не должно достаться другой.
        foreach ((OperationEntity record, Repayment repayment) in joined.OrderByDescending(pair => pair.Record == chosen))
        {
            OperationEntity? payment = payments
                .Find(candidate => candidate.Date == repayment.Operation.Date && candidate.Amount == repayment.Operation.Amount);

            if (payment is not null)
            {
                payments.Remove(payment);
            }

            if (payment is not null || record == chosen)
            {
                incomes.Add(repayment);
            }
        }

        if (incomes.Count == 0)
        {
            return;
        }

        OperationEntity[] transfers = await TransferLinker
            .ConvertAsync(_context, incomes.Select(income => income.Operation).ToArray(), source, cancellationToken)
            .ConfigureAwait(false);

        foreach ((Repayment income, OperationEntity transfer) in incomes.Zip(transfers))
        {
            income.Operation = transfer;
        }
    }

    /*
     * Находит погашения другого кредитного счёта деньгами с card. О таком переводе банк делает запись и на счёте card,
     * в тот же день и на ту же сумму.
     */
    private async IAsyncEnumerable<(OperationEntity Record, Repayment Repayment)> FindSentAsync(
        OperationEntity[] records,
        AccountEntity card,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        DateOnly[] days = records.Select(record => record.Date).Distinct().ToArray();
        IQueryable<OperationEntity> transfers = _context.Operations
            .Where(operation => operation.AccountId == card.Id
                && operation.Kind == OperationKind.Transfer
                && days.Contains(operation.Date)
                && _context.CreditAccounts.Any(credit => credit.Id == operation.TargetAccountId));
        List<Repayment> repayments = await FindRestsAsync(transfers, card, cancellationToken).ToListAsync(cancellationToken).ConfigureAwait(false);

        foreach (OperationEntity record in records)
        {
            Repayment? repayment = repayments.Find(repayment => repayment.Operation.Date == record.Date && repayment.Rest == record.Amount);
            if (repayment is not null)
            {
                repayment.Rest = 0;

                yield return (record, repayment);
            }
        }
    }

    // Возвращает переводы на счёт и его поступления из выписки, вторая сторона которых неизвестна.
    private IAsyncEnumerable<Repayment> FindRepaymentsAsync(
        IReadOnlyCollection<OperationEntity> records,
        AccountEntity card,
        CancellationToken cancellationToken)
    {
        DateOnly from = records.Min(record => record.Date).AddDays(-MAX_DELAY_DAYS);
        DateOnly to = records.Max(record => record.Date);
        IQueryable<OperationEntity> operations = _context.Operations
            .Where(operation => operation.UserId == card.UserId
                && !operation.IsPending
                && operation.Date >= from
                && operation.Date <= to
                && (operation.TargetAccountId == card.Id
                    || (operation.AccountId == card.Id
                        && operation.Kind == OperationKind.Income
                        && operation.ImportKey != null
                        && operation.Mcc == null
                        && operation.ExternalAccountNumber == null)));

        return FindRestsAsync(operations, card, cancellationToken);
    }

    // У перевода между кредитными счетами записи есть на обоих, поэтому записи другого счёта в сумму не входят.
    private async IAsyncEnumerable<Repayment> FindRestsAsync(
        IQueryable<OperationEntity> operations,
        AccountEntity card,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        RepaymentRecordEntity[] known = await _context.RepaymentRecords
            .AsNoTracking()
            .Where(record => operations.Any(operation => operation.Id == record.OperationId)
                && !_context.StatementRows.Any(row => row.UserId == record.UserId && row.ImportKey == record.ImportKey && row.AccountId != card.Id))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        ILookup<Guid, decimal> amounts = known.ToLookup(record => record.OperationId, record => record.Amount);
        IAsyncEnumerable<OperationEntity> ordered = operations.OrderBy(operation => operation.Id).AsAsyncEnumerable();
        await foreach (OperationEntity operation in ordered.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return new Repayment(operation, operation.Amount - amounts[operation.Id].Sum());
        }
    }

    // Из подходящих погашений выбирается ближайшее по дню, а в один день — то, которое уже стало переводом.
    private static Repayment? Find(List<Repayment> repayments, OperationEntity record, Func<Repayment, bool> isSuitable)
    {
        return repayments
            .Where(repayment => repayment.Operation.Date <= record.Date
                && repayment.Operation.Date >= record.Date.AddDays(-MAX_DELAY_DAYS)
                && isSuitable(repayment))
            .OrderByDescending(repayment => repayment.Operation.Date)
            .ThenByDescending(repayment => repayment.IsTransfer)
            .FirstOrDefault();
    }

    // Rest — часть суммы, о которой записей банка ещё нет.
    private sealed class Repayment(OperationEntity operation, decimal rest)
    {
        public OperationEntity Operation { get; set; } = operation;

        public bool IsTransfer { get; } = operation.Kind == OperationKind.Transfer;

        public decimal Rest { get; set; } = rest;
    }
}
