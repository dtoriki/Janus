using Janus.Api.Resources;
using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Janus.Api.Services;

/*
 * Загружает операции выписки на счета пользователя. Повторная загрузка того же периода добавляет только новые.
 * Правки пользователя в загруженных раньше операциях сохраняются.
 */
internal sealed class StatementImporter
{
    private readonly JanusBudgetContext _context;
    private readonly BudgetReader _reader;

    public StatementImporter(JanusBudgetContext context, BudgetReader reader)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reader);

        _context = context;
        _reader = reader;
    }

    public async Task<StatementPreview> PreviewAsync(Guid userId, BankStatement statement, CancellationToken cancellationToken)
    {
        // Несколько счетов могут кончаться на одни и те же цифры: тогда подходит первый, а выбор остаётся за пользователем.
        Dictionary<string, Guid> accountIds = [];
        IAsyncEnumerable<AccountEntity> accounts = _context.Accounts
            .AsNoTracking()
            .Where(account => account.UserId == userId && account.Bank == Bank.AlfaBank && account.BankAccountDigits != null)
            .OrderBy(account => account.CreatedAtUtc)
            .AsAsyncEnumerable();
        await foreach (AccountEntity account in accounts.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            accountIds.TryAdd(account.BankAccountDigits!, account.Id);
        }

        StatementAccount[] statementAccounts = statement.Operations
            .GroupBy(operation => operation.AccountNumber)
            .Select(operations => new StatementAccount(
                operations.Key,
                statement.AccountNames[operations.Key],
                operations.Count(),
                operations.Where(operation => operation.Kind == OperationKind.Income).Sum(operation => operation.Amount),
                operations.Where(operation => operation.Kind == OperationKind.Expense).Sum(operation => operation.Amount),
                accountIds.TryGetValue(GetDigits(operations.Key), out Guid id) ? id : null))
            .ToArray();

        return new StatementPreview(
            Bank.AlfaBank,
            statement.Operations.Min(operation => operation.Date),
            statement.Operations.Max(operation => operation.Date),
            statement.ForeignCount,
            statementAccounts);
    }

    // Возвращает ключ текста с причиной отказа или null.
    public async Task<string?> ValidateAsync(Guid userId, ImportStatementRequest request, BankStatement statement, CancellationToken cancellationToken)
    {
        if (request.Today == default)
        {
            return ApiTexts.DATE_REQUIRED;
        }

        Guid[] ids = request.Accounts.Select(account => account.AccountId).OfType<Guid>().ToArray();
        bool isRepeated = ids.Distinct().Count() != ids.Length
            || request.Accounts.DistinctBy(account => account.Number).Count() != request.Accounts.Length;
        if (isRepeated || request.Accounts.Any(account => !statement.AccountNames.ContainsKey(account.Number)))
        {
            return ApiTexts.STATEMENT_ACCOUNTS_INVALID;
        }

        if (request.Accounts.Any(account => account.AccountId is null && string.IsNullOrWhiteSpace(account.Name)))
        {
            return ApiTexts.ACCOUNT_NAME_REQUIRED;
        }

        if (request.Accounts.Any(account => account.Balance is { } balance && !BudgetWriter.IsAmountValid(Math.Abs(balance))))
        {
            return ApiTexts.AMOUNT_INVALID;
        }

        int count = await _context.Accounts
            .CountAsync(account => account.UserId == userId && ids.Contains(account.Id), cancellationToken)
            .ConfigureAwait(false);

        return count == ids.Length ? null : ApiTexts.ACCOUNT_NOT_FOUND;
    }

    public async Task<ImportResult> ImportAsync(Guid userId, ImportStatementRequest request, BankStatement statement, CancellationToken cancellationToken)
    {
        // Остаток считается по уже записанным операциям, но виден должен быть только вместе с ними.
        await using IDbContextTransaction transaction = await _context.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<string, OperationEntity> known = await _context.Operations
            .Where(operation => operation.UserId == userId && operation.ImportKey != null)
            .ToDictionaryAsync(operation => operation.ImportKey!, cancellationToken)
            .ConfigureAwait(false);
        CategoryPicker categories = await CategoryPicker.CreateAsync(_context, userId, request.UseBankCategories, cancellationToken).ConfigureAwait(false);

        ImportResult result = new(0, 0, 0);
        List<(AccountEntity Account, decimal Balance)> balances = [];

        foreach (ImportAccountRequest target in request.Accounts)
        {
            AccountEntity account = await GetAccountAsync(userId, target, cancellationToken).ConfigureAwait(false);
            StatementOperation[] operations = statement.Operations.Where(operation => operation.AccountNumber == target.Number).ToArray();
            ImportResult part = ImportAccount(account, operations, known, categories);
            result = new ImportResult(
                result.AddedCount + part.AddedCount,
                result.KnownCount + part.KnownCount,
                result.RemovedCount + part.RemovedCount);

            if (target.Balance is { } balance)
            {
                balances.Add((account, balance));
            }
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await SetBalancesAsync(userId, balances, request.Today, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return result;
    }

    private ImportResult ImportAccount(
        AccountEntity account,
        StatementOperation[] operations,
        Dictionary<string, OperationEntity> known,
        CategoryPicker categories)
    {
        HashSet<string> keys = operations.Select(operation => operation.Key).ToHashSet();
        DateOnly from = operations.Min(operation => operation.Date);
        DateOnly to = operations.Max(operation => operation.Date);

        // Непроведённые операции этого периода, которых в новой выписке в прежнем виде нет.
        List<OperationEntity> pending = known.Values
            .Where(operation => operation.IsPending
                && operation.AccountId == account.Id
                && operation.Date >= from
                && operation.Date <= to
                && !keys.Contains(operation.ImportKey!))
            .ToList();
        int knownCount = 0;

        // В выписке новые операции идут первыми, поэтому каждой следующей достаётся более ранний Id.
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;

        foreach (StatementOperation operation in operations)
        {
            OperationEntity? entity = known.GetValueOrDefault(operation.Key) ?? TakePending(pending, operation);

            if (entity is null)
            {
                createdAt = createdAt.AddMilliseconds(-1);
                _context.Operations.Add(CreateOperation(Guid.CreateVersion7(createdAt), account, operation, categories));
                continue;
            }

            knownCount++;
            entity.ImportKey = operation.Key;
            entity.IsPending = operation.IsPending;

            if (entity.CategoryId is null && entity.Kind == operation.Kind)
            {
                entity.CategoryId = categories.PickFromBank(operation);
            }
        }

        // Банк их отменил или провёл с другой суммой: тогда вместо них уже добавлены новые.
        _context.Operations.RemoveRange(pending);

        return new ImportResult(operations.Length - knownCount, knownCount, pending.Count);
    }

    // При проведении банк меняет описание операции, а день, сумму и код точки обычно нет.
    private static OperationEntity? TakePending(List<OperationEntity> pending, StatementOperation operation)
    {
        OperationEntity? match = pending.Find(entity => entity.Date == operation.Date
            && entity.Kind == operation.Kind
            && entity.Amount == operation.Amount
            && entity.Mcc == operation.Mcc);

        if (match is not null)
        {
            pending.Remove(match);
        }

        return match;
    }

    private static OperationEntity CreateOperation(Guid id, AccountEntity account, StatementOperation operation, CategoryPicker categories)
    {
        return new OperationEntity()
        {
            Id = id,
            UserId = account.UserId,
            Kind = operation.Kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = account.Id,
            CategoryId = categories.Pick(operation),
            Mcc = operation.Mcc,
            Title = operation.Title,
            ImportKey = operation.Key,
            IsPending = operation.IsPending,
        };
    }

    private async Task<AccountEntity> GetAccountAsync(Guid userId, ImportAccountRequest target, CancellationToken cancellationToken)
    {
        AccountEntity account;
        if (target.AccountId is { } id)
        {
            account = await _context.Accounts
                .SingleAsync(entity => entity.Id == id && entity.UserId == userId, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            account = new AccountEntity() { Id = Guid.CreateVersion7(), UserId = userId, Name = target.Name!.Trim() };
            _context.Accounts.Add(account);
        }

        account.Bank = Bank.AlfaBank;
        account.BankAccountDigits = GetDigits(target.Number);

        // Раз по счёту снова загружают операции, им пользуются.
        account.IsClosed = false;

        return account;
    }

    // Начальный остаток подбирается так, чтобы сегодняшний совпал с указанным.
    private async Task SetBalancesAsync(
        Guid userId,
        List<(AccountEntity Account, decimal Balance)> balances,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        if (balances.Count == 0)
        {
            return;
        }

        Dictionary<Guid, decimal> current = await _reader.GetAccountsAsync(userId, today)
            .ToDictionaryAsync(account => account.Id, account => account.Balance, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        foreach ((AccountEntity account, decimal balance) in balances)
        {
            account.OpeningBalance += balance - current[account.Id];
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string GetDigits(string number)
    {
        return number.Length > BudgetLimits.BANK_ACCOUNT_DIGITS_MAX_LENGTH ? number[^BudgetLimits.BANK_ACCOUNT_DIGITS_MAX_LENGTH..] : number;
    }
}
