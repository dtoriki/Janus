using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Превращает доходы и расходы выписок в переводы между счетами пользователя. Второй счёт известен, если банк назвал его номер
 * или если для договора пользователь раньше указал счёт, или если на другом счёте в тот же день есть
 * встречный перевод на ту же сумму. Перевод, у которого вторая сторона ещё не загружена, получает её ключ, когда загружают вторую выписку.
 * Операции, которые изменил пользователь, и операции в обработке не трогает.
 */
internal sealed class TransferLinker
{
    private readonly JanusBudgetContext _context;
    private readonly Func<string, AccountEntity?> _findAccount;
    private readonly Func<OperationEntity, AccountEntity?> _findCard;
    private readonly Func<OperationEntity, AccountEntity?> _findNamedCard;
    private readonly Func<string?, AccountEntity?> _findSource;
    private readonly AccountEntity? _brokerage;
    private readonly IReadOnlySet<Guid> _brokerageIds;
    private readonly List<OperationEntity> _transfers;

    /*
     * findAccount возвращает счёт пользователя по полному номеру или null. findCard возвращает кредитный счёт, который пользователь указал
     * для договора операции, findNamedCard — тот, в выписке которого банк пишет о погашении по этому договору.
     * findSource возвращает по ключу строки счёт, который пользователь указал для договора поступления.
     * brokerage — счёт для переводов, в которых банк назвал брокерский счёт без номера, brokerageIds — все брокерские счета.
     */
    public TransferLinker(
        JanusBudgetContext context,
        IEnumerable<OperationEntity> known,
        Func<string, AccountEntity?> findAccount,
        Func<OperationEntity, AccountEntity?> findCard,
        Func<OperationEntity, AccountEntity?> findNamedCard,
        Func<string?, AccountEntity?> findSource,
        AccountEntity? brokerage,
        IReadOnlySet<Guid> brokerageIds)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(known);
        ArgumentNullException.ThrowIfNull(findAccount);
        ArgumentNullException.ThrowIfNull(findCard);
        ArgumentNullException.ThrowIfNull(findNamedCard);
        ArgumentNullException.ThrowIfNull(findSource);
        ArgumentNullException.ThrowIfNull(brokerageIds);

        _context = context;
        _findAccount = findAccount;
        _findCard = findCard;
        _findNamedCard = findNamedCard;
        _findSource = findSource;
        _brokerage = brokerage;
        _brokerageIds = brokerageIds;
        _transfers = known
            .Where(operation => operation.Kind == OperationKind.Transfer && (operation.ImportKey is null || operation.TargetImportKey is null))
            .ToList();
    }

    /*
     * Узнаёт в операции перевод, который уже записан с другого счёта или введён вручную. Если остаток счёта указан в этой загрузке,
     * начальный вычисляется заново, и прежняя поправка в нём не нужна.
     */
    public bool TryAdopt(AccountEntity account, StatementOperation operation, bool isBalanceGiven)
    {
        if (operation.IsPending || operation.Mcc is not null)
        {
            return false;
        }

        bool isExpense = operation.Kind == OperationKind.Expense;
        AccountEntity? source = FindSource(operation.Kind, operation.CounterpartyNumber, operation.Key, account.Id);
        bool isTransfer = operation.CounterpartyNumber is not null || source is not null || AlfaBankStatement.IsOwnTransfer(operation.Title);
        Guid? otherId = operation.CounterpartyNumber is null ? source?.Id : _findAccount(operation.CounterpartyNumber)?.Id;

        OperationEntity? transfer = _transfers.Find(entity => entity.Date == operation.Date
            && entity.Amount == operation.Amount
            && (isExpense ? entity.AccountId : entity.TargetAccountId) == account.Id
            && (isExpense ? entity.ImportKey : entity.TargetImportKey) is null
            && (isTransfer || (isExpense ? entity.TargetImportKey : entity.ImportKey) is not null)
            && (otherId is null || (isExpense ? entity.TargetAccountId : entity.AccountId) == otherId));

        if (transfer is null)
        {
            return false;
        }

        decimal? change = isExpense ? transfer.OpeningChange : transfer.TargetOpeningChange;
        if (isBalanceGiven && change is not null)
        {
            account.OpeningBalance -= change.Value;
            change = null;
        }

        if (isExpense)
        {
            (transfer.ImportKey, transfer.OpeningChange) = (operation.Key, change);
        }
        else
        {
            (transfer.TargetImportKey, transfer.TargetOpeningChange) = (operation.Key, change);
        }

        return true;
    }

    // Возвращает число получившихся переводов.
    public int Link(IReadOnlyCollection<OperationEntity> operations)
    {
        OperationEntity[] legs = operations.Where(CanLink).ToArray();
        ILookup<(DateOnly, decimal), OperationEntity> byAmount = legs.ToLookup(leg => (leg.Date, leg.Amount));
        HashSet<OperationEntity> linked = [];

        // Номер счёта и договор надёжнее совпадения сумм, поэтому сначала связываются операции с ними.
        foreach (OperationEntity leg in legs.OrderBy(GetPriority))
        {
            if (linked.Contains(leg) || !TryFindOther(leg, out AccountEntity? other) || other?.Id == leg.AccountId)
            {
                continue;
            }

            OperationEntity? pair = byAmount[(leg.Date, leg.Amount)]
                .FirstOrDefault(candidate => !linked.Contains(candidate) && IsPair(leg, candidate, other));

            if (pair is not null)
            {
                Merge(_context, leg, pair);
                linked.UnionWith([leg, pair]);
            }
            else if (other is not null && !IsPairRequired(leg))
            {
                LinkOneSide(leg, other);
                linked.Add(leg);
            }
        }

        return linked.Count(leg => leg.Kind == OperationKind.Transfer);
    }

    /*
     * Делает переводами операции одного счёта, для которых пользователь сам указал второй счёт.
     * Встречная операция из выписки второго счёта — тот же перевод, поэтому вместе они становятся одной.
     * Возвращает переводы в порядке исходных операций.
     */
    public static async Task<OperationEntity[]> ConvertAsync(
        JanusBudgetContext context,
        IReadOnlyList<OperationEntity> legs,
        AccountEntity other,
        CancellationToken cancellationToken)
    {
        OperationKind kind = legs[0].Kind == OperationKind.Expense ? OperationKind.Income : OperationKind.Expense;
        List<OperationEntity> candidates = await FindCandidates(context, other, kind).ToListAsync(cancellationToken).ConfigureAwait(false);

        // Merge переносит записи о погашении к оставшейся операции, поэтому они должны быть в контексте.
        await context.RepaymentRecords.Where(record => record.UserId == other.UserId).LoadAsync(cancellationToken).ConfigureAwait(false);
        List<OperationEntity> transfers = [];

        foreach (OperationEntity leg in legs)
        {
            OperationEntity? pair = candidates.Find(candidate => candidate.Date == leg.Date && candidate.Amount == leg.Amount);

            if (pair is null)
            {
                LinkOneSide(leg, other);
                transfers.Add(leg);
            }
            else
            {
                candidates.Remove(pair);
                transfers.Add(Merge(context, leg, pair));
            }
        }

        return transfers.ToArray();
    }

    // Возвращает операции из выписки счёта, которые могут оказаться второй стороной перевода.
    public static IQueryable<OperationEntity> FindCandidates(JanusBudgetContext context, AccountEntity account, OperationKind kind)
    {
        return context.Operations
            .Where(operation => operation.AccountId == account.Id
                && operation.Kind == kind
                && operation.ImportKey != null
                && operation.Mcc == null
                && !operation.IsPending
                && !operation.IsTrade);
    }

    public static void SetTransfer(OperationEntity operation, Guid accountId, Guid targetAccountId)
    {
        operation.Kind = OperationKind.Transfer;
        operation.AccountId = accountId;
        operation.TargetAccountId = targetAccountId;
        operation.CategoryId = null;
        operation.Mcc = null;
        operation.ExternalAccountNumber = null;
        operation.IsTrade = false;
    }

    // Категорию даёт пользователь или его прошлый выбор, поэтому операция с ней уже не считается прежней.
    public static bool IsUntouched(OperationEntity operation)
    {
        return operation.CategoryId is null && !operation.IsEdited;
    }

    // Возвращает false, если операция не перевод или её номер не принадлежит пользователю. Без номера второй счёт остаётся null.
    private bool TryFindOther(OperationEntity leg, out AccountEntity? other)
    {
        if ((FindRepaidCard(leg, _findCard) ?? FindRepaidCard(leg, _findNamedCard)) is { } card)
        {
            other = card;

            return true;
        }

        if (FindSource(leg) is { } source)
        {
            other = source;

            return true;
        }

        other = leg.ExternalAccountNumber is not null
            ? _findAccount(leg.ExternalAccountNumber)
            : AlfaBankStatement.IsBrokerageTransfer(leg.Title) ? _brokerage : null;

        return leg.ExternalAccountNumber is null ? AlfaBankStatement.IsOwnTransfer(leg.Title) || IsWithdrawal(leg) : other is not null;
    }

    // По договору погашают расходом с другого счёта. Расход самого кредитного счёта — запись о погашении, её разбирает RepaymentLinker.
    private static AccountEntity? FindRepaidCard(OperationEntity leg, Func<OperationEntity, AccountEntity?> findCard)
    {
        AccountEntity? card = leg.Kind == OperationKind.Expense && leg.ExternalAccountNumber is null ? findCard(leg) : null;

        return card?.Id == leg.AccountId ? null : card;
    }

    private AccountEntity? FindSource(OperationEntity leg)
    {
        return FindSource(leg.Kind, leg.ExternalAccountNumber, leg.ImportKey, leg.AccountId);
    }

    // Номер счёта, который назвал банк, важнее договора.
    private AccountEntity? FindSource(OperationKind kind, string? number, string? key, Guid accountId)
    {
        AccountEntity? source = kind == OperationKind.Income && number is null ? _findSource(key) : null;

        return source?.Id == accountId ? null : source;
    }

    // Пока пользователь сам не указал счёт для договора, погашение должно быть видно и по поступлению на кредитный счёт.
    private bool IsPairRequired(OperationEntity leg)
    {
        return FindRepaidCard(leg, _findCard) is null && FindRepaidCard(leg, _findNamedCard) is not null;
    }

    // С брокерского счёта деньги выводят только на свои счета, но банк не всегда называет вывод переводом между ними.
    private bool IsWithdrawal(OperationEntity leg)
    {
        return leg.Kind == OperationKind.Expense && _brokerageIds.Contains(leg.AccountId);
    }

    // Чем надёжнее известен второй счёт, тем раньше операция получает свою пару.
    private int GetPriority(OperationEntity leg)
    {
        if (leg.ExternalAccountNumber is not null
            || FindRepaidCard(leg, _findCard) is not null
            || FindRepaidCard(leg, _findNamedCard) is not null
            || FindSource(leg) is not null)
        {
            return 0;
        }

        return AlfaBankStatement.IsOwnTransfer(leg.Title) ? 1 : 2;
    }

    // Без номера одинаковой суммы мало: обе операции должны быть переводами между своими счетами.
    private bool IsPair(OperationEntity leg, OperationEntity candidate, AccountEntity? other)
    {
        bool isCandidateKnown = candidate.ExternalAccountNumber is not null && _findAccount(candidate.ExternalAccountNumber)?.Id == leg.AccountId;
        bool isCandidateOpen = candidate.ExternalAccountNumber is null && (other is not null || AlfaBankStatement.IsOwnTransfer(candidate.Title) || IsWithdrawal(leg));

        return candidate.Kind != leg.Kind
            && candidate.AccountId != leg.AccountId
            && (other is null || candidate.AccountId == other.Id)
            && (isCandidateKnown || isCandidateOpen);
    }

    private bool CanLink(OperationEntity operation)
    {
        bool isNew = _context.Entry(operation).State == EntityState.Added;

        return operation.Kind != OperationKind.Transfer
            && !operation.IsPending
            && !operation.IsTrade
            && operation.Mcc is null
            && (isNew || operation.ExternalAccountNumber is not null || IsUntouched(operation));
    }

    // Доход и расход — одна операция: остаётся расход, а ключ дохода переходит к нему.
    private static OperationEntity Merge(JanusBudgetContext context, OperationEntity leg, OperationEntity pair)
    {
        (OperationEntity expense, OperationEntity income) = leg.Kind == OperationKind.Expense ? (leg, pair) : (pair, leg);
        string? incomeKey = income.ImportKey;

        // Вместе с доходом удалились бы и записи о погашении, которые к нему относятся.
        foreach (RepaymentRecordEntity record in context.RepaymentRecords.Local.Where(record => record.OperationId == income.Id).ToArray())
        {
            context.Entry(record).Property(entity => entity.OperationId).CurrentValue = expense.Id;
        }

        context.Operations.Remove(income);

        SetTransfer(expense, expense.AccountId, income.AccountId);
        expense.TargetImportKey = incomeKey;
        expense.TargetOpeningChange = income.OpeningChange;

        return expense;
    }

    private static void LinkOneSide(OperationEntity leg, AccountEntity other)
    {
        bool isExpense = leg.Kind == OperationKind.Expense;
        decimal? change = null;

        /*
         * Остаток, с которым счёт создали, уже учитывает переводы до этого дня. У счёта, который создаётся сейчас,
         * времени создания ещё нет, а его остаток вычисляется после загрузки. Операции, введённые вручную, меняют остаток всегда.
         */
        if (leg.ImportKey is not null && other.CreatedAtUtc != default)
        {
            change = OperationSides.GetOpeningChange(other, leg.Date, isExpense ? -leg.Amount : leg.Amount);
            other.OpeningBalance += change.Value;
        }

        if (isExpense)
        {
            leg.TargetOpeningChange = change;
        }
        else
        {
            (leg.ImportKey, leg.TargetImportKey) = (null, leg.ImportKey);
            (leg.OpeningChange, leg.TargetOpeningChange) = (change, leg.OpeningChange);
        }

        SetTransfer(leg, isExpense ? leg.AccountId : other.Id, isExpense ? other.Id : leg.AccountId);
    }
}
