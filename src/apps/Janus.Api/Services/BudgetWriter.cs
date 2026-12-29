using Janus.Api.Resources;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Изменяет счета, категории и операции одного пользователя. Чужая запись для него не существует.
 * Методы проверки возвращают ключ текста с причиной отказа или null.
 * Изменение, которому помешал одновременный запрос, выполняется заново: методы с Once в имени — одна такая попытка.
 */
internal sealed class BudgetWriter
{
    private readonly JanusBudgetContext _context;
    private readonly IAccountKind[] _kinds;
    private readonly ContractAccounts _contracts;
    private readonly OperationSides _sides;

    public BudgetWriter(JanusBudgetContext context, IEnumerable<IAccountKind> kinds, ContractAccounts contracts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(contracts);

        _context = context;
        _kinds = kinds.ToArray();
        _contracts = contracts;
        _sides = new OperationSides(context);
    }

    public string? Validate(SaveAccountRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return ApiTexts.ACCOUNT_NAME_REQUIRED;
        }

        if (!string.IsNullOrEmpty(request.BankAccountDigits)
            && (request.Bank is null || !request.BankAccountDigits.All(char.IsAsciiDigit)))
        {
            return ApiTexts.BANK_ACCOUNT_DIGITS_INVALID;
        }

        if (request.ContractNumbers?.All(ContractNumber.IsValid) == false)
        {
            return ApiTexts.CONTRACT_NUMBER_INVALID;
        }

        if (!IsAmountValid(Math.Abs(request.OpeningBalance)))
        {
            return ApiTexts.AMOUNT_INVALID;
        }

        return _kinds.Select(kind => kind.Validate(request)).FirstOrDefault(reason => reason is not null);
    }

    // Дополняет Validate проверками, которым нужны данные счёта.
    public async Task<string?> ValidateChangeAsync(Guid userId, Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        foreach (IAccountKind kind in _kinds)
        {
            if (await kind.ValidateChangeAsync(userId, id, request, cancellationToken).ConfigureAwait(false) is { } reason)
            {
                return reason;
            }
        }

        return await ValidateContractsAsync(userId, id, request, cancellationToken).ConfigureAwait(false);
    }

    // Договор принадлежит только одному счёту. У нового счёта id равен null.
    public async Task<string?> ValidateContractsAsync(Guid userId, Guid? id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        return request.ContractNumbers is { Count: > 0 } numbers && await _contracts.IsTakenAsync(userId, id, numbers, cancellationToken).ConfigureAwait(false)
            ? ApiTexts.CONTRACT_NUMBER_TAKEN
            : null;
    }

    public static string? Validate(SaveCategoryRequest request)
    {
        if (request.Kind == OperationKind.Transfer)
        {
            return ApiTexts.CATEGORY_KIND_INVALID;
        }

        return string.IsNullOrWhiteSpace(request.Name) ? ApiTexts.CATEGORY_NAME_REQUIRED : null;
    }

    // Лишние знаки база округлила бы молча, и остаток разошёлся бы с тем, что ввёл пользователь.
    public static bool IsAmountValid(decimal amount)
    {
        return amount <= BudgetLimits.AMOUNT_MAX && decimal.Round(amount, BudgetLimits.AMOUNT_SCALE) == amount;
    }

    public async Task<string?> ValidateAsync(Guid userId, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0 || !IsAmountValid(request.Amount))
        {
            return ApiTexts.AMOUNT_INVALID;
        }

        if (request.Date == default)
        {
            return ApiTexts.DATE_REQUIRED;
        }

        bool isTransfer = request.Kind == OperationKind.Transfer;
        if (isTransfer != request.TargetAccountId.HasValue || request.TargetAccountId == request.AccountId)
        {
            return ApiTexts.TARGET_ACCOUNT_INVALID;
        }

        if (isTransfer && !string.IsNullOrWhiteSpace(request.Category))
        {
            return ApiTexts.CATEGORY_KIND_INVALID;
        }

        if (!string.IsNullOrWhiteSpace(request.Mcc) && (isTransfer || !MccCode.IsValid(request.Mcc)))
        {
            return ApiTexts.MCC_INVALID;
        }

        if (!string.IsNullOrEmpty(request.ExternalAccountNumber) && !IsExternalTransferValid(request))
        {
            return ApiTexts.EXTERNAL_ACCOUNT_INVALID;
        }

        int accountCount = await _context.Accounts
            .CountAsync(
                account => account.UserId == userId && (account.Id == request.AccountId || account.Id == request.TargetAccountId),
                cancellationToken)
            .ConfigureAwait(false);

        return accountCount == (isTransfer ? 2 : 1) ? null : ApiTexts.ACCOUNT_NOT_FOUND;
    }

    public async Task<Guid> CreateAccountAsync(Guid userId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        AccountEntity account = new() { Id = Guid.CreateVersion7(), UserId = userId };
        _context.Accounts.Add(account);
        await ApplyAsync(account, request, cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return account.Id;
    }

    public async Task<bool> UpdateAccountAsync(Guid userId, Guid id, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        AccountEntity? account = await FindAccountAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return false;
        }

        await ApplyAsync(account, request, cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Записывает в контекст только вид счёта и данные этого вида.
    public async Task ApplyKindAsync(Guid accountId, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        foreach (IAccountKind kind in _kinds)
        {
            await kind.ApplyAsync(accountId, request, cancellationToken).ConfigureAwait(false);
        }
    }

    public Task<AccountDeletionStatus> DeleteAccountAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => DeleteAccountOnceAsync(userId, id, cancellationToken));
    }

    /*
     * Закрывается только пустой счёт: иначе деньги и бумаги на нём пропали бы из виду.
     * Плановые платежи изменили бы остаток позже, поэтому их тоже быть не должно.
     */
    public async Task<AccountClosingStatus> CloseAccountAsync(Guid userId, Guid id, DateOnly on, CancellationToken cancellationToken)
    {
        AccountEntity? account = await FindAccountAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return AccountClosingStatus.NotFound;
        }

        decimal change = await _context.Operations
            .Where(operation => operation.AccountId == id || operation.TargetAccountId == id)
            .SumAsync(
                operation => operation.Kind == OperationKind.Income || operation.TargetAccountId == id ? operation.Amount : -operation.Amount,
                cancellationToken)
            .ConfigureAwait(false);
        bool hasPlanned = await _context.Operations
            .AnyAsync(operation => (operation.AccountId == id || operation.TargetAccountId == id) && operation.Date > on, cancellationToken)
            .ConfigureAwait(false);
        decimal balance = account.OpeningBalance + change;
        bool hasAssets = false;
        foreach (IAccountKind kind in _kinds)
        {
            balance += await kind.GetChangesAsync(userId, id, cancellationToken)
                .Select(kindChange => kindChange.Amount)
                .SumAsync(cancellationToken)
                .ConfigureAwait(false);
            hasAssets |= await kind.HasAssetsAsync(id, cancellationToken).ConfigureAwait(false);
        }

        if (hasAssets)
        {
            return AccountClosingStatus.HasAssets;
        }

        if (balance < 0)
        {
            return AccountClosingStatus.NegativeBalance;
        }

        if (balance != 0 || hasPlanned)
        {
            return AccountClosingStatus.HasMoney;
        }

        account.IsClosed = true;
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return AccountClosingStatus.Closed;
    }

    public async Task<bool> ReopenAccountAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        AccountEntity? account = await FindAccountAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return false;
        }

        account.IsClosed = false;
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    // Возвращает null, если такое название уже есть.
    public Task<Guid?> CreateCategoryAsync(Guid userId, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => CreateCategoryOnceAsync(userId, request, cancellationToken));
    }

    public Task<CategorySaveStatus> UpdateCategoryAsync(Guid userId, Guid id, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => UpdateCategoryOnceAsync(userId, id, request, cancellationToken));
    }

    public Task<bool> DeleteCategoryAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => DeleteCategoryOnceAsync(userId, id, cancellationToken));
    }

    public Task<Guid> CreateOperationAsync(Guid userId, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => CreateOperationOnceAsync(userId, request, cancellationToken));
    }

    public Task<bool> UpdateOperationAsync(Guid userId, Guid id, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => UpdateOperationOnceAsync(userId, id, request, cancellationToken));
    }

    public Task<bool> DeleteOperationAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return ConflictRetry.RunAsync(_context, () => DeleteOperationOnceAsync(userId, id, cancellationToken));
    }

    private async Task<AccountDeletionStatus> DeleteAccountOnceAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        AccountEntity? account = await FindAccountAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (account is null)
        {
            return AccountDeletionStatus.NotFound;
        }

        if (await HasOperationsAsync(id, cancellationToken).ConfigureAwait(false))
        {
            return AccountDeletionStatus.HasOperations;
        }

        _context.Accounts.Remove(account);

        // Между проверкой и удалением могла появиться операция: её защищает внешний ключ, а повтор найдёт её при проверке.
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return AccountDeletionStatus.Deleted;
    }

    private async Task<Guid?> CreateCategoryOnceAsync(Guid userId, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        if (await FindCategoryAsync(userId, request.Kind, request.Name, cancellationToken).ConfigureAwait(false) is not null)
        {
            return null;
        }

        CategoryEntity category = AddCategory(userId, request.Kind, request.Name);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return category.Id;
    }

    private async Task<CategorySaveStatus> UpdateCategoryOnceAsync(Guid userId, Guid id, SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        CategoryEntity? category = await FindCategoryAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (category is null || category.Kind != request.Kind)
        {
            return CategorySaveStatus.NotFound;
        }

        CategoryEntity? namesake = await FindCategoryAsync(userId, request.Kind, request.Name, cancellationToken).ConfigureAwait(false);
        if (namesake is not null && namesake.Id != id)
        {
            return CategorySaveStatus.NameTaken;
        }

        category.Name = request.Name.Trim();
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return CategorySaveStatus.Saved;
    }

    private async Task<bool> DeleteCategoryOnceAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        CategoryEntity? category = await FindCategoryAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (category is null)
        {
            return false;
        }

        _context.Categories.Remove(category);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task<Guid> CreateOperationOnceAsync(Guid userId, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        OperationEntity operation = new() { Id = Guid.CreateVersion7(), UserId = userId };
        Apply(operation, request);
        operation.CategoryId = await GetCategoryIdAsync(userId, request, cancellationToken).ConfigureAwait(false);
        _context.Operations.Add(operation);
        await ApplyCategoryToSameTitleAsync(operation, request, cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return operation.Id;
    }

    private async Task<bool> UpdateOperationOnceAsync(Guid userId, Guid id, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        OperationEntity? operation = await FindOperationAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (operation is null)
        {
            return false;
        }

        if (request is { Kind: OperationKind.Transfer, TargetAccountId: { } targetId })
        {
            await _contracts.RememberAsync(operation, request.AccountId, targetId, cancellationToken).ConfigureAwait(false);
        }

        AccountEntity? card = await FindRepaidCardAsync(operation, request, cancellationToken).ConfigureAwait(false);
        if (card is not null && await JoinRepaymentsAsync(operation, card, request, cancellationToken).ConfigureAwait(false))
        {
            await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return true;
        }

        if (IsBecomingTransfer(operation, request))
        {
            operation = await ConvertToTransferAsync(operation, request, cancellationToken).ConfigureAwait(false);
        }

        await _sides.ChangeAsync(operation, request, cancellationToken).ConfigureAwait(false);
        Apply(operation, request);
        operation.CategoryId = await GetCategoryIdAsync(userId, request, cancellationToken).ConfigureAwait(false);
        await ApplyCategoryToSameTitleAsync(operation, request, cancellationToken).ConfigureAwait(false);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    private async Task<bool> DeleteOperationOnceAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        OperationEntity? operation = await FindOperationAsync(userId, id, cancellationToken).ConfigureAwait(false);
        if (operation is null)
        {
            return false;
        }

        // Вместе с операцией уходят и строки банка, из которых она собрана. Повторная загрузка вернёт и её, и их.
        StatementRowEntity[] rows = await _context.StatementRows
            .Where(row => row.UserId == userId
                && (row.ImportKey == operation.ImportKey
                    || row.ImportKey == operation.TargetImportKey
                    || _context.RepaymentRecords.Any(record => record.OperationId == id && record.UserId == userId && record.ImportKey == row.ImportKey)))
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        await _sides.UndoAsync(operation, cancellationToken).ConfigureAwait(false);
        _context.StatementRows.RemoveRange(rows);
        _context.Operations.Remove(operation);
        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }

    private Task<AccountEntity?> FindAccountAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return _context.Accounts.FirstOrDefaultAsync(account => account.Id == id && account.UserId == userId, cancellationToken);
    }

    private Task<CategoryEntity?> FindCategoryAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return _context.Categories.FirstOrDefaultAsync(category => category.Id == id && category.UserId == userId, cancellationToken);
    }

    /*
     * «Кафе» и «кафе» — одна категория. Названия сравниваются здесь, а не в запросе:
     * правила регистра для кириллицы зависят от настроек базы.
     */
    private async Task<CategoryEntity?> FindCategoryAsync(Guid userId, OperationKind kind, string name, CancellationToken cancellationToken)
    {
        return await _context.Categories
            .Where(category => category.UserId == userId && category.Kind == kind)
            .AsAsyncEnumerable()
            .FirstOrDefaultAsync(category => string.Equals(category.Name, name.Trim(), StringComparison.OrdinalIgnoreCase), cancellationToken)
            .ConfigureAwait(false);
    }

    // Новая категория сохраняется вместе с операцией, для которой её вписали.
    private async Task<Guid?> GetCategoryIdAsync(Guid userId, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Category))
        {
            return null;
        }

        CategoryEntity category = await FindCategoryAsync(userId, request.Kind, request.Category, cancellationToken).ConfigureAwait(false)
            ?? AddCategory(userId, request.Kind, request.Category);

        return category.Id;
    }

    // Остальные операции сохраняются вместе с этой: либо категорию получают все, либо никто.
    private async Task ApplyCategoryToSameTitleAsync(OperationEntity operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        if (!request.ApplyCategoryToSameTitle || operation.CategoryId is null || operation.Title is null)
        {
            return;
        }

        IAsyncEnumerable<OperationEntity> others = _context.Operations
            .Where(other => other.UserId == operation.UserId
                && other.Kind == operation.Kind
                && other.Title == operation.Title
                && other.ExternalAccountNumber == null
                && !other.IsTrade
                && other.Id != operation.Id
                && other.CategoryId != operation.CategoryId)
            .AsAsyncEnumerable();
        await foreach (OperationEntity other in others.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            other.CategoryId = operation.CategoryId;
            other.IsEdited = true;
        }
    }

    // Возвращает кредитный счёт, если его расход из выписки пользователь назвал погашением этого же счёта.
    private async Task<AccountEntity?> FindRepaidCardAsync(OperationEntity operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        bool isRepayment = operation is { Kind: OperationKind.Expense, IsPending: false, ImportKey: not null }
            && request.Kind == OperationKind.Transfer
            && request.TargetAccountId == operation.AccountId;

        return !isRepayment
            ? null
            : await _context.Accounts
                .FirstOrDefaultAsync(
                    account => account.Id == operation.AccountId && _context.CreditAccounts.Any(credit => credit.Id == account.Id),
                    cancellationToken)
                .ConfigureAwait(false);
    }

    /*
     * Возвращает true, если погашение уже есть среди операций и запись присоединена к нему. Иначе погашением станет она сама.
     * Остальные записи с тем же названием, для которых погашения нет, не меняются: о них пользователь решит отдельно.
     */
    private async Task<bool> JoinRepaymentsAsync(
        OperationEntity operation,
        AccountEntity card,
        SaveOperationRequest request,
        CancellationToken cancellationToken)
    {
        AccountEntity source = await _context.Accounts.SingleAsync(account => account.Id == request.AccountId, cancellationToken).ConfigureAwait(false);
        OperationEntity[] others = await FindSameTitleAsync(operation, request).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        OperationEntity[] rest = await new RepaymentLinker(_context)
            .JoinAsync(operation, others.Where(other => other.ImportKey is not null), card, source, cancellationToken)
            .ConfigureAwait(false);

        if (!rest.Contains(operation))
        {
            return true;
        }

        RepaymentLinker.Convert(operation, card, source);

        return false;
    }

    // Второй счёт проверен раньше вместе со всем запросом, поэтому он есть.
    private async Task<OperationEntity> ConvertToTransferAsync(OperationEntity operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        Guid otherId = operation.Kind == OperationKind.Expense ? request.TargetAccountId!.Value : request.AccountId;
        AccountEntity other = await _context.Accounts.SingleAsync(account => account.Id == otherId, cancellationToken).ConfigureAwait(false);
        OperationEntity[] others = await FindSameTitleAsync(operation, request).ToArrayAsync(cancellationToken).ConfigureAwait(false);
        OperationEntity[] transfers = await TransferLinker.ConvertAsync(_context, [operation, .. others], other, cancellationToken).ConfigureAwait(false);
        foreach (OperationEntity transfer in transfers)
        {
            transfer.IsEdited = true;
        }

        return transfers[0];
    }

    // Возвращает остальные операции, которые пользователь попросил сделать переводами вместе с этой.
    private IAsyncEnumerable<OperationEntity> FindSameTitleAsync(OperationEntity operation, SaveOperationRequest request)
    {
        return !request.ApplyTransferToSameTitle || operation.Title is null
            ? AsyncEnumerable.Empty<OperationEntity>()
            : _context.Operations
                .Where(entity => entity.UserId == operation.UserId
                    && entity.AccountId == operation.AccountId
                    && entity.Kind == operation.Kind
                    && entity.Title == operation.Title
                    && entity.ExternalAccountNumber == null
                    && !entity.IsTrade
                    && !entity.IsPending
                    && entity.Id != operation.Id)
                .AsAsyncEnumerable();
    }

    private CategoryEntity AddCategory(Guid userId, OperationKind kind, string name)
    {
        CategoryEntity category = new() { Id = Guid.CreateVersion7(), UserId = userId, Kind = kind, Name = name.Trim() };
        _context.Categories.Add(category);

        return category;
    }

    private Task<OperationEntity?> FindOperationAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return _context.Operations.FirstOrDefaultAsync(operation => operation.Id == id && operation.UserId == userId, cancellationToken);
    }

    // Кроме операций, у счёта бывают записи, о которых знает только его вид.
    private async Task<bool> HasOperationsAsync(Guid accountId, CancellationToken cancellationToken)
    {
        bool hasOperations = await _context.Operations
            .AnyAsync(operation => operation.AccountId == accountId || operation.TargetAccountId == accountId, cancellationToken)
            .ConfigureAwait(false);
        foreach (IAccountKind kind in _kinds)
        {
            hasOperations = hasOperations || await kind.HasRecordsAsync(accountId, cancellationToken).ConfigureAwait(false);
        }

        return hasOperations;
    }

    private async Task ApplyAsync(AccountEntity account, SaveAccountRequest request, CancellationToken cancellationToken)
    {
        account.Name = request.Name.Trim();
        account.OpeningBalance = request.OpeningBalance;
        account.Bank = request.Bank;
        account.BankAccountDigits = string.IsNullOrEmpty(request.BankAccountDigits) ? null : request.BankAccountDigits;

        if (request.ContractNumbers is not null)
        {
            await _contracts.ReplaceAsync(account.UserId, account.Id, request.ContractNumbers, cancellationToken).ConfigureAwait(false);
        }

        await ApplyKindAsync(account.Id, request, cancellationToken).ConfigureAwait(false);
    }

    // Расход остаётся на счёте, с которого ушли деньги, а доход — на счёте, куда они пришли.
    private static bool IsBecomingTransfer(OperationEntity operation, SaveOperationRequest request)
    {
        return request.Kind == OperationKind.Transfer
            && !operation.IsPending
            && ((operation.Kind == OperationKind.Expense && request.AccountId == operation.AccountId)
                || (operation.Kind == OperationKind.Income && request.TargetAccountId == operation.AccountId));
    }

    // У перевода нет категории и торговой точки, а счёт пользователя, который в нём участвует, один.
    private static bool IsExternalTransferValid(SaveOperationRequest request)
    {
        return request.Kind != OperationKind.Transfer
            && request.ExternalAccountNumber!.Length == BudgetLimits.BANK_ACCOUNT_NUMBER_LENGTH
            && request.ExternalAccountNumber.All(char.IsAsciiDigit)
            && string.IsNullOrWhiteSpace(request.Category)
            && string.IsNullOrWhiteSpace(request.Mcc);
    }

    private static void Apply(OperationEntity operation, SaveOperationRequest request)
    {
        // С категорией, кодом или другим видом это уже обычная операция: так решил пользователь.
        operation.IsTrade = operation.IsTrade
            && request.Kind == operation.Kind
            && request.AccountId == operation.AccountId
            && string.IsNullOrEmpty(request.ExternalAccountNumber)
            && string.IsNullOrWhiteSpace(request.Category)
            && string.IsNullOrWhiteSpace(request.Mcc);
        operation.IsEdited = true;
        operation.Kind = request.Kind;
        operation.Date = request.Date;
        operation.Amount = request.Amount;
        operation.AccountId = request.AccountId;
        operation.TargetAccountId = request.TargetAccountId;
        operation.Mcc = string.IsNullOrWhiteSpace(request.Mcc) ? null : request.Mcc;
        operation.Title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim();
        operation.ExternalAccountNumber = string.IsNullOrEmpty(request.ExternalAccountNumber) ? null : request.ExternalAccountNumber;
    }
}
