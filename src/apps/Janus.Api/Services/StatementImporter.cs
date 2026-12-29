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
 * Правки пользователя в загруженных раньше операциях сохраняются. Переводы между его счетами связывает TransferLinker.
 */
internal sealed class StatementImporter
{
    // Строка выписки в обработке в том виде, в каком её дал банк: операцию пользователь мог изменить.
    private sealed record PendingRow(string Key, OperationEntity Operation, Guid AccountId, OperationKind Kind, DateOnly Date, decimal Amount, string? Mcc);

    private readonly JanusBudgetContext _context;
    private readonly BudgetReader _reader;
    private readonly BudgetWriter _writer;
    private readonly ContractAccounts _contracts;

    public StatementImporter(JanusBudgetContext context, BudgetReader reader, BudgetWriter writer, ContractAccounts contracts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(contracts);

        _context = context;
        _reader = reader;
        _writer = writer;
        _contracts = contracts;
    }

    public async Task<StatementPreview> PreviewAsync(Guid userId, BankStatement statement, CancellationToken cancellationToken)
    {
        // Несколько счетов могут кончаться на одни и те же цифры: тогда подходит первый, а выбор остаётся за пользователем.
        AccountEntity[] accounts = await GetBankAccounts(userId).AsNoTracking().ToArrayAsync(cancellationToken).ConfigureAwait(false);
        ILookup<string, Guid> accountIds = accounts.ToLookup(account => account.BankAccountDigits!, account => account.Id);

        // У счёта для инвестиций банк вместо двадцати цифр может назвать номер договора.
        Dictionary<string, AccountEntity> contracts = await _contracts.LoadAsync(userId, cancellationToken).ConfigureAwait(false);

        StatementAccount[] statementAccounts = statement.Operations
            .GroupBy(operation => operation.AccountNumber)
            .Select(operations => new StatementAccount(
                operations.Key,
                statement.Accounts[operations.Key].Name,
                operations.Count(),
                operations.Where(operation => operation.Kind == OperationKind.Income).Sum(operation => operation.Amount),
                operations.Where(operation => operation.Kind == OperationKind.Expense).Sum(operation => operation.Amount),
                FindId(operations.Key),
                statement.Accounts[operations.Key].Kind,
                statement.Accounts[operations.Key].Settings))
            .ToArray();

        // Списание со счёта выписки — пополнение для счёта, на который ушли деньги.
        StatementAccount[] counterparties = statement.Operations
            .Where(operation => operation.CounterpartyNumber is not null && !statement.Accounts.ContainsKey(operation.CounterpartyNumber))
            .GroupBy(operation => operation.CounterpartyNumber!)
            .Select(operations => new StatementAccount(
                operations.Key,
                string.Empty,
                operations.Count(),
                operations.Where(operation => operation.Kind == OperationKind.Expense).Sum(operation => operation.Amount),
                operations.Where(operation => operation.Kind == OperationKind.Income).Sum(operation => operation.Amount),
                FindId(operations.Key),
                AlfaBankStatement.FindKind(operations.Key)))
            .ToArray();

        return new StatementPreview(
            Bank.AlfaBank,
            statement.Operations.Min(operation => operation.Date),
            statement.Operations.Max(operation => operation.Date),
            statement.ForeignCount,
            statementAccounts)
        {
            Counterparties = counterparties,
        };

        Guid? FindId(string number)
        {
            return contracts.GetValueOrDefault(number)?.Id ?? accountIds[GetDigits(number)].Select(id => (Guid?)id).FirstOrDefault();
        }
    }

    /*
     * Если ту же выписку одновременно загрузил другой запрос, загрузка повторяется с начала вместе с проверкой
     * и находит операции уже загруженными.
     */
    public Task<ImportOutcome> ImportAsync(
        Guid userId,
        ImportStatementRequest request,
        BankStatement statement,
        CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => ImportOnceAsync(userId, request, statement, cancellationToken));
    }

    private async Task<ImportOutcome> ImportOnceAsync(
        Guid userId,
        ImportStatementRequest request,
        BankStatement statement,
        CancellationToken cancellationToken)
    {
        ImportStatementRequest resolved = await UseLoadedAccountsAsync(userId, request, statement, cancellationToken).ConfigureAwait(false);
        if (await ValidateAsync(userId, resolved, statement, cancellationToken).ConfigureAwait(false) is { } reason)
        {
            return new ImportRefusal(reason);
        }

        return await SaveAsync(userId, resolved, statement, cancellationToken).ConfigureAwait(false);
    }

    /*
     * Если все операции номера уже загружены, новый счёт для него — повтор прошлой загрузки: он остался бы пустым.
     * Вместо него берётся счёт, на который операции попали тогда.
     */
    private async Task<ImportStatementRequest> UseLoadedAccountsAsync(
        Guid userId,
        ImportStatementRequest request,
        BankStatement statement,
        CancellationToken cancellationToken)
    {
        HashSet<string> newNumbers = request.Accounts.Where(account => account.AccountId is null).Select(account => account.Number).ToHashSet();
        string[] keys = statement.Operations
            .Where(operation => newNumbers.Contains(operation.AccountNumber)
                || (operation.CounterpartyNumber is not null && newNumbers.Contains(operation.CounterpartyNumber)))
            .Select(operation => operation.Key)
            .Distinct()
            .ToArray();
        if (keys.Length == 0)
        {
            return request;
        }

        Dictionary<string, Guid> rows = await _context.StatementRows
            .Where(row => row.UserId == userId && keys.Contains(row.ImportKey))
            .ToDictionaryAsync(row => row.ImportKey, row => row.AccountId, cancellationToken)
            .ConfigureAwait(false);
        if (rows.Count == 0)
        {
            return request;
        }

        Dictionary<string, Guid> counterparties = await FindCounterpartiesAsync(userId, keys, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, string> digits = await GetBankAccounts(userId)
            .ToDictionaryAsync(account => account.Id, account => account.BankAccountDigits!, cancellationToken)
            .ConfigureAwait(false);
        HashSet<Guid> used = request.Accounts.Select(account => account.AccountId).OfType<Guid>().ToHashSet();

        return request with
        {
            Accounts = request.Accounts
                .Select(account => account.AccountId is null && FindLoaded(account.Number) is { } id && used.Add(id) ? account with { AccountId = id } : account)
                .ToArray(),
        };

        Guid? FindLoaded(string number)
        {
            string[] own = statement.Operations.Where(operation => operation.AccountNumber == number).Select(operation => operation.Key).ToArray();
            string[] loaded = own.Length > 0
                ? own
                : statement.Operations.Where(operation => operation.CounterpartyNumber == number).Select(operation => operation.Key).ToArray();
            if (loaded.Length == 0 || !loaded.All(rows.ContainsKey))
            {
                return null;
            }

            // Счёт, от которого в выписке есть только номер, виден как вторая сторона переводов.
            Dictionary<string, Guid> accounts = own.Length > 0 ? rows : counterparties;
            Guid[] ids = loaded.Where(accounts.ContainsKey).Select(key => accounts[key]).Distinct().ToArray();

            return ids.Length == 1 && digits.GetValueOrDefault(ids[0]) == GetDigits(number) ? ids[0] : null;
        }
    }

    // Возвращает по ключу строки выписки счёт на другой стороне перевода.
    private async Task<Dictionary<string, Guid>> FindCounterpartiesAsync(Guid userId, string[] keys, CancellationToken cancellationToken)
    {
        Dictionary<string, Guid> counterparties = [];
        IAsyncEnumerable<OperationEntity> transfers = _context.Operations
            .AsNoTracking()
            .Where(operation => operation.UserId == userId
                && operation.Kind == OperationKind.Transfer
                && (keys.Contains(operation.ImportKey) || keys.Contains(operation.TargetImportKey)))
            .AsAsyncEnumerable();
        await foreach (OperationEntity transfer in transfers.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if (transfer.ImportKey is not null)
            {
                counterparties[transfer.ImportKey] = transfer.TargetAccountId!.Value;
            }

            if (transfer.TargetImportKey is not null)
            {
                counterparties[transfer.TargetImportKey] = transfer.AccountId;
            }
        }

        return counterparties;
    }

    // Возвращает ключ текста с причиной отказа или null.
    private async Task<string?> ValidateAsync(Guid userId, ImportStatementRequest request, BankStatement statement, CancellationToken cancellationToken)
    {
        if (request.Today == default)
        {
            return ApiTexts.DATE_REQUIRED;
        }

        Guid[] ids = request.Accounts.Select(account => account.AccountId).OfType<Guid>().ToArray();
        HashSet<string> numbers = GetNumbers(statement);
        bool isRepeated = ids.Distinct().Count() != ids.Length
            || request.Accounts.DistinctBy(account => account.Number).Count() != request.Accounts.Length;
        if (isRepeated || request.Accounts.Any(account => !numbers.Contains(account.Number)))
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

        string? settingsReason = request.Accounts
            .Select(account => account.Settings is null ? null : _writer.Validate(account.Settings))
            .FirstOrDefault(reason => reason is not null);
        if (settingsReason is not null)
        {
            return settingsReason;
        }

        string[] contracts = request.Accounts.SelectMany(account => account.ContractNumbers ?? []).ToArray();
        if (!contracts.All(ContractNumber.IsValid))
        {
            return ApiTexts.CONTRACT_NUMBER_INVALID;
        }

        // Один договор не может принадлежать двум счетам этой же загрузки.
        if (request.Accounts.SelectMany(account => (account.ContractNumbers ?? []).Distinct()).GroupBy(number => number).Any(group => group.Count() > 1))
        {
            return ApiTexts.CONTRACT_NUMBER_TAKEN;
        }

        int count = await _context.Accounts
            .CountAsync(account => account.UserId == userId && ids.Contains(account.Id), cancellationToken)
            .ConfigureAwait(false);

        if (count != ids.Length)
        {
            return ApiTexts.ACCOUNT_NOT_FOUND;
        }

        foreach (ImportAccountRequest account in request.Accounts.Where(account => account.AccountId is not null && account.Settings is not null))
        {
            if (await _writer.ValidateChangeAsync(userId, account.AccountId!.Value, account.Settings!, cancellationToken).ConfigureAwait(false) is { } reason)
            {
                return reason;
            }
        }

        foreach (ImportAccountRequest account in request.Accounts.Where(account => account.ContractNumbers is { Count: > 0 }))
        {
            if (await _contracts.IsTakenAsync(userId, account.AccountId, account.ContractNumbers!, cancellationToken).ConfigureAwait(false))
            {
                return ApiTexts.CONTRACT_NUMBER_TAKEN;
            }
        }

        return null;
    }

    private async Task<ImportResult> SaveAsync(Guid userId, ImportStatementRequest request, BankStatement statement, CancellationToken cancellationToken)
    {
        // Остаток считается по уже записанным операциям, но виден должен быть только вместе с ними.
        await using IDbContextTransaction transaction = await _context.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        OperationEntity[] stored = await _context.Operations
            .Where(operation => operation.UserId == userId
                && (operation.ImportKey != null || operation.TargetImportKey != null || operation.Kind == OperationKind.Transfer))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        // У перевода между двумя счетами с выписками два ключа: по каждому находится одна и та же операция.
        Dictionary<string, OperationEntity> known = stored
            .SelectMany(operation => new[] { operation.ImportKey, operation.TargetImportKey }.OfType<string>().Select(key => (Key: key, Operation: operation)))
            .ToDictionary(pair => pair.Key, pair => pair.Operation);
        RepaymentRecordEntity[] repaymentRecords = await _context.RepaymentRecords
            .Where(record => record.UserId == userId)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        HashSet<string> records = repaymentRecords.Select(record => record.ImportKey).ToHashSet();
        CategoryPicker categories = await CategoryPicker.CreateAsync(_context, userId, request.UseBankCategories, cancellationToken).ConfigureAwait(false);

        Dictionary<string, AccountEntity> accounts = [];
        foreach (ImportAccountRequest target in request.Accounts)
        {
            accounts.Add(target.Number, await GetAccountAsync(userId, target, cancellationToken).ConfigureAwait(false));
        }

        AccountEntity[] bankAccounts = await GetBankAccounts(userId).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        HashSet<string> numbers = GetNumbers(statement);
        Dictionary<Guid, AccountEntity> knownAccounts = accounts.Values.Union(bankAccounts).ToDictionary(account => account.Id);
        HashSet<Guid> brokerageIds = await FindBrokerageIdsAsync(knownAccounts.Keys, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> creditIds = await FindCreditIdsAsync(knownAccounts.Keys, cancellationToken).ConfigureAwait(false);
        StatementRows rows = await StatementRows.LoadAsync(_context, userId, cancellationToken).ConfigureAwait(false);
        Dictionary<string, AccountEntity> contracts = await LoadContractsAsync(userId, request.Accounts, accounts, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> cardIds = await FindCreditIdsAsync(contracts.Values.Select(account => account.Id).ToHashSet(), cancellationToken).ConfigureAwait(false);

        // Пополнение счёта, операции которого загружены, видно среди них. Поэтому без номера оно относится только к счёту без операций.
        HashSet<string> loadedNumbers = statement.Operations.Select(operation => operation.AccountNumber).ToHashSet();
        AccountEntity[] brokerages = brokerageIds
            .Select(id => knownAccounts[id])
            .Where(account => !account.IsClosed
                && !rows.HasRows(account.Id)
                && !accounts.Any(pair => pair.Value.Id == account.Id && loadedNumbers.Contains(pair.Key)))
            .ToArray();

        // Договоры видны после того, как сохранены строки этой выписки.
        Lazy<Dictionary<string, Guid>> contractAccounts = new(() => rows.FindContractAccounts(creditIds));
        TransferLinker linker = new(
            _context,
            stored,
            number => FindAccount(number, numbers, accounts, bankAccounts),
            operation => FindByContract(operation.ImportKey, true),
            operation => rows.FindContract(operation.ImportKey) is { } contract && contractAccounts.Value.TryGetValue(contract, out Guid id)
                ? knownAccounts.GetValueOrDefault(id)
                : null,
            key => FindByContract(key, false),
            brokerages.Length == 1 ? brokerages[0] : null,
            brokerageIds);

        ImportResult result = new(0, 0, 0);
        List<(AccountEntity Account, decimal Balance)> balances = [];

        foreach (ImportAccountRequest target in request.Accounts)
        {
            AccountEntity account = accounts[target.Number];
            StatementOperation[] operations = statement.Operations.Where(operation => operation.AccountNumber == target.Number).ToArray();
            ImportResult part = ImportAccount(account, target.Balance is not null, brokerageIds.Contains(account.Id), operations, known, records, categories, linker, rows);
            result = new ImportResult(
                result.AddedCount + part.AddedCount,
                result.KnownCount + part.KnownCount,
                result.RemovedCount + part.RemovedCount);

            if (target.Balance is { } balance)
            {
                balances.Add((account, balance));
            }
        }

        result = result with { TransferCount = linker.Link(GetTrackedOperations()) };

        HashSet<Guid> addedIds = GetTrackedOperations()
            .Where(operation => _context.Entry(operation).State == EntityState.Added)
            .Select(operation => operation.Id)
            .ToHashSet();
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Присоединённая запись — не новая операция, а ещё одна строка о погашении, которое уже есть.
        int joinedCount = await JoinRepaymentsAsync(creditIds.Select(id => knownAccounts[id]), addedIds, cancellationToken).ConfigureAwait(false);
        result = result with { AddedCount = result.AddedCount - joinedCount, KnownCount = result.KnownCount + joinedCount };
        await SetBalancesAsync(userId, balances, request.Today, cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return result;

        // Кредитный счёт договора погашают, а с остальных по договору приходят деньги.
        AccountEntity? FindByContract(string? key, bool isCard)
        {
            return rows.FindContract(key) is { } number
                && contracts.TryGetValue(number, out AccountEntity? account)
                && cardIds.Contains(account.Id) == isCard
                    ? account
                    : null;
        }
    }

    private ImportResult ImportAccount(
        AccountEntity account,
        bool isBalanceGiven,
        bool isBrokerage,
        StatementOperation[] operations,
        Dictionary<string, OperationEntity> known,
        HashSet<string> records,
        CategoryPicker categories,
        TransferLinker linker,
        StatementRows rows)
    {
        // На счёт, от которого в выписке есть только номер, попадают лишь переводы.
        if (operations.Length == 0)
        {
            return new ImportResult(0, 0, 0);
        }

        HashSet<string> keys = operations.Select(operation => operation.Key).ToHashSet();
        DateOnly from = operations.Min(operation => operation.Date);
        DateOnly to = operations.Max(operation => operation.Date);

        // Непроведённые операции этого периода, которых в новой выписке в прежнем виде нет.
        List<PendingRow> pending = known
            .Where(pair => pair.Value.IsPending && !keys.Contains(pair.Key))
            .Select(pair => FindPending(pair.Key, pair.Value, rows))
            .OfType<PendingRow>()
            .Where(row => row.AccountId == account.Id && row.Date >= from && row.Date <= to)
            .ToList();
        int knownCount = 0;

        // В выписке новые операции идут первыми, поэтому каждой следующей достаётся более ранний Id.
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;

        foreach (StatementOperation operation in operations)
        {
            rows.Save(account, operation);

            // Пользователь уже отметил, что это запись о погашении, которое есть среди операций.
            if (records.Contains(operation.Key))
            {
                knownCount++;
                continue;
            }

            bool isTrade = isBrokerage && AlfaBankStatement.IsTrade(operation.Title);
            PendingRow? posted = known.ContainsKey(operation.Key) ? null : TakePending(pending, operation);
            OperationEntity? entity = posted?.Operation ?? known.GetValueOrDefault(operation.Key);

            if (entity is null && linker.TryAdopt(account, operation, isBalanceGiven))
            {
                knownCount++;
                continue;
            }

            if (entity is null)
            {
                createdAt = createdAt.AddMilliseconds(-1);
                _context.Operations.Add(CreateOperation(Guid.CreateVersion7(createdAt), account, operation, isTrade, categories));
                continue;
            }

            knownCount++;

            // У проведённой операции ключ новый, и прежней её строки в выписке уже нет.
            if (posted is not null)
            {
                rows.Remove(posted.Key);
                ReplaceKey(entity, posted.Key, operation.Key);
            }

            UpdateOperation(entity, operation, isTrade, categories, rows);
        }

        /*
         * Банк их отменил или провёл с другой суммой: тогда вместо них уже добавлены новые.
         * Переводом операцию в обработке делает только пользователь, поэтому такие остаются.
         */
        PendingRow[] cancelled = pending.Where(row => row.Operation.Kind != OperationKind.Transfer).ToArray();
        _context.Operations.RemoveRange(cancelled.Select(row => row.Operation));
        foreach (PendingRow row in cancelled)
        {
            rows.Remove(row.Key);
        }

        return new ImportResult(operations.Length - knownCount, knownCount, cancelled.Length);
    }

    // Возвращает число присоединённых записей среди добавленных этой загрузкой.
    private async Task<int> JoinRepaymentsAsync(
        IEnumerable<AccountEntity> accounts,
        HashSet<Guid> addedIds,
        CancellationToken cancellationToken)
    {
        RepaymentLinker linker = new(_context);
        int count = 0;
        foreach (AccountEntity account in accounts)
        {
            OperationEntity[] records = await linker.JoinKnownAsync(account, cancellationToken).ConfigureAwait(false);
            count += records.Count(record => addedIds.Contains(record.Id));
        }

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return count;
    }

    private static void UpdateOperation(
        OperationEntity entity,
        StatementOperation operation,
        bool isTrade,
        CategoryPicker categories,
        StatementRows rows)
    {
        // Вторая сторона перевода может остаться в обработке, когда первая уже проведена.
        string? otherKey = entity.ImportKey == operation.Key ? entity.TargetImportKey : entity.ImportKey;
        entity.IsPending = operation.IsPending || StatementRows.IsPending(rows.Find(otherKey));

        // Перевод уже связан с обоими счетами, остальное в нём менять незачем.
        if (entity.Kind == OperationKind.Transfer)
        {
            return;
        }

        bool isUntouched = TransferLinker.IsUntouched(entity);
        if (entity.IsTrade || entity.Kind != operation.Kind || entity.CategoryId is not null || entity.ExternalAccountNumber is not null)
        {
            return;
        }

        if (isUntouched && entity.Mcc is null && operation.CounterpartyNumber is not null)
        {
            entity.ExternalAccountNumber = operation.CounterpartyNumber;
        }
        else if (isTrade)
        {
            entity.IsTrade = isUntouched;
        }
        else
        {
            entity.CategoryId = categories.PickFromBank(operation);
        }
    }

    // При проведении банк меняет описание операции, а день, сумму и код точки обычно нет.
    private static PendingRow? TakePending(List<PendingRow> pending, StatementOperation operation)
    {
        PendingRow? match = pending.Find(row => row.Date == operation.Date
            && row.Kind == operation.Kind
            && row.Amount == operation.Amount
            && row.Mcc == operation.Mcc);

        if (match is not null)
        {
            pending.Remove(match);
        }

        return match;
    }

    // Возвращает null, если в обработке другая сторона перевода. Без сохранённой строки её данные берутся из операции.
    private static PendingRow? FindPending(string key, OperationEntity operation, StatementRows rows)
    {
        if (rows.Find(key) is { } row)
        {
            return StatementRows.IsPending(row) ? new PendingRow(key, operation, row.AccountId, row.Kind, row.Date, row.Amount, row.Mcc) : null;
        }

        bool isTarget = operation.TargetImportKey == key;
        OperationKind side = isTarget ? OperationKind.Income : OperationKind.Expense;

        return new PendingRow(
            key,
            operation,
            isTarget ? operation.TargetAccountId!.Value : operation.AccountId,
            operation.Kind == OperationKind.Transfer ? side : operation.Kind,
            operation.Date,
            operation.Amount,
            operation.Mcc);
    }

    private static void ReplaceKey(OperationEntity operation, string oldKey, string newKey)
    {
        if (operation.ImportKey == oldKey)
        {
            operation.ImportKey = newKey;
        }
        else
        {
            operation.TargetImportKey = newKey;
        }
    }

    private static OperationEntity CreateOperation(
        Guid id,
        AccountEntity account,
        StatementOperation operation,
        bool isTrade,
        CategoryPicker categories)
    {
        return new OperationEntity()
        {
            Id = id,
            UserId = account.UserId,
            Kind = operation.Kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = account.Id,
            CategoryId = operation.CounterpartyNumber is null && !isTrade ? categories.Pick(operation) : null,
            Mcc = isTrade ? null : operation.Mcc,
            Title = operation.Title,
            ExternalAccountNumber = isTrade ? null : operation.CounterpartyNumber,
            ImportKey = operation.Key,
            IsPending = operation.IsPending,
            IsTrade = isTrade,
        };
    }

    // Возвращает договоры с учётом тех, что указаны в этой загрузке, и записывает их в контекст.
    private async Task<Dictionary<string, AccountEntity>> LoadContractsAsync(
        Guid userId,
        IReadOnlyList<ImportAccountRequest> targets,
        Dictionary<string, AccountEntity> accounts,
        CancellationToken cancellationToken)
    {
        Dictionary<string, AccountEntity> contracts = await _contracts.LoadAsync(userId, cancellationToken).ConfigureAwait(false);
        foreach (ImportAccountRequest target in targets.Where(target => target.ContractNumbers is not null))
        {
            AccountEntity account = accounts[target.Number];
            string[] numbers = target.ContractNumbers!.Distinct().ToArray();
            await _contracts.ReplaceAsync(userId, account.Id, numbers, cancellationToken).ConfigureAwait(false);

            foreach (string number in contracts.Where(pair => pair.Value.Id == account.Id).Select(pair => pair.Key).Except(numbers).ToArray())
            {
                contracts.Remove(number);
            }

            foreach (string number in numbers)
            {
                contracts[number] = account;
            }
        }

        return contracts;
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

        if (target.Settings is not null)
        {
            await _writer.ApplyKindAsync(account.Id, target.Settings, cancellationToken).ConfigureAwait(false);
        }

        return account;
    }

    private IQueryable<AccountEntity> GetBankAccounts(Guid userId)
    {
        return _context.Accounts
            .Where(account => account.UserId == userId && account.Bank == Bank.AlfaBank && account.BankAccountDigits != null)
            .OrderBy(account => account.CreatedAtUtc);
    }

    // Счета, которые создаёт или меняет эта загрузка, есть только в контексте.
    private async Task<HashSet<Guid>> FindBrokerageIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        await _context.BrokerageAccounts.Where(brokerage => ids.Contains(brokerage.Id)).LoadAsync(cancellationToken).ConfigureAwait(false);

        return _context.BrokerageAccounts.Local.Select(brokerage => brokerage.Id).Intersect(ids).ToHashSet();
    }

    private async Task<HashSet<Guid>> FindCreditIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        await _context.CreditAccounts.Where(credit => ids.Contains(credit.Id)).LoadAsync(cancellationToken).ConfigureAwait(false);

        return _context.CreditAccounts.Local.Select(credit => credit.Id).Intersect(ids).ToHashSet();
    }

    private OperationEntity[] GetTrackedOperations()
    {
        return _context.ChangeTracker
            .Entries<OperationEntity>()
            .Where(entry => entry.State != EntityState.Deleted)
            .Select(entry => entry.Entity)
            .ToArray();
    }

    /*
     * Счёт, выбранный для номера в этой загрузке, известен точно. Если пользователь номер пропустил, счёта нет, даже когда цифры подходят.
     * Номера из прошлых выписок узнаются по последним цифрам, и только если такой счёт один.
     */
    private static AccountEntity? FindAccount(
        string number,
        HashSet<string> statementNumbers,
        Dictionary<string, AccountEntity> accounts,
        AccountEntity[] bankAccounts)
    {
        if (accounts.TryGetValue(number, out AccountEntity? account) || statementNumbers.Contains(number))
        {
            return account;
        }

        AccountEntity[] matches = bankAccounts.Where(entity => entity.BankAccountDigits == GetDigits(number)).ToArray();

        return matches.Length == 1 ? matches[0] : null;
    }

    // Номера счетов выписки и счетов, на которые с них переводили деньги или с которых их получали.
    private static HashSet<string> GetNumbers(BankStatement statement)
    {
        return statement.Accounts.Keys.Concat(statement.Operations.Select(operation => operation.CounterpartyNumber).OfType<string>()).ToHashSet();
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

        Dictionary<Guid, decimal> current = await _reader.GetAccountsAsync(userId, today, cancellationToken)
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
