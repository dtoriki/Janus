using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Поля новой или существующей операции: расхода, дохода или перевода.
/// </summary>
/// <remarks>
/// Причину отказа форма показывает под полями, введённое при этом сохраняется.
/// </remarks>
public partial class OperationForm : BudgetComponentBase
{
    // Погашение — тоже перевод, но на кредитный счёт.
    private static readonly (OperationKind Kind, bool IsRepayment, string Key)[] _kinds =
    [
        (OperationKind.Expense, false, BudgetMudTexts.EXPENSE),
        (OperationKind.Income, false, BudgetMudTexts.INCOME),
        (OperationKind.Transfer, false, BudgetMudTexts.TRANSFER),
        (OperationKind.Transfer, true, BudgetMudTexts.REPAYMENT),
    ];

    // Счёт, от которого известен только номер.
    private static readonly Guid _externalAccount = Guid.AllBitsSet;

    private OperationKind _kind;
    private bool _isRepayment;
    private decimal? _amount;
    private Guid _accountId;
    private Guid? _targetAccountId;
    private string? _category;
    private string? _suggestedCategory;
    private string? _mcc;
    private DateTime? _date;
    private string? _title;
    private IReadOnlyList<SameTitleCount> _sameTitleCounts = [];
    private bool _isForSameTitle;
    private int _sameTransferCount;
    private bool _isTransferForSameTitle;
    private string? _failure;
    private bool _isChecked;

    // Кнопки на время сохранения не отключаются: отключённая потеряла бы фокус, и Esc перестал бы закрывать окно.
    private bool _isBusy;

    private IReadOnlyList<AccountDetails> Accounts => Options.Accounts;

    private IReadOnlyList<MccDetails> Mccs => Options.Mccs;

    private OperationDetails? Operation => Options.Operation;

    private DateOnly Today => Options.Today;

    private bool IsTransfer => _kind == OperationKind.Transfer;

    // Без кредитного счёта гасить нечего.
    private bool HasCards => RepaymentAccounts.SelectCards(Accounts).Any();

    private string? ExternalNumber => Operation?.ExternalAccountNumber;

    private bool IsExternal => IsTransfer && (_accountId == _externalAccount || _targetAccountId == _externalAccount);

    // Расход остаётся на счёте, с которого ушли деньги, а доход — на счёте, куда они пришли. Иначе это уже другая операция.
    private bool IsBecomingTransfer => IsRepaymentRecord || (IsTransfer
        && !IsExternal
        && ((Operation?.Kind == OperationKind.Expense && _accountId == Operation.AccountId)
            || (Operation?.Kind == OperationKind.Income && _targetAccountId == Operation.AccountId)));

    // Расход кредитного счёта, которым банк записал погашение этого же счёта.
    private bool IsRepaymentRecord => _isRepayment && Operation?.Kind == OperationKind.Expense && _targetAccountId == Operation.AccountId;

    // Деньги за сделку остаются ими, пока пользователь не поменял вид и не указал категорию или код.
    private bool IsTradeKept => Operation is { IsTrade: true }
        && _kind == Operation.Kind
        && _accountId == Operation.AccountId
        && string.IsNullOrWhiteSpace(_category)
        && string.IsNullOrEmpty(_mcc);

    private bool IsMccInvalid => !IsTransfer && !string.IsNullOrEmpty(_mcc) && !MccCode.IsValid(_mcc);

    private int ChangedCount => SameTitleSummary.CountChanged(_sameTitleCounts, _category);

    private int ReplacedCount => SameTitleSummary.CountReplaced(_sameTitleCounts, _category);

    /// <summary>
    /// Возвращает или задаёт идентификатор формы. По нему её отправляет кнопка, которая стоит вне формы.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string FormId { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт данные и действия формы.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public OperationFormOptions Options { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт действие после сохранения.
    /// </summary>
    [Parameter]
    public EventCallback OnSaved { get; set; }

    /// <summary>
    /// Возвращает или задаёт действие после удаления.
    /// </summary>
    [Parameter]
    public EventCallback OnDeleted { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationForm"/>.
    /// </summary>
    public OperationForm()
    {
    }

    /// <summary>
    /// Удаляет операцию. Причину отказа показывает под полями.
    /// </summary>
    /// <returns>Задача, которая завершается вместе с удалением.</returns>
    public async Task DeleteAsync()
    {
        if (_isBusy || Options.OnDelete is null)
        {
            return;
        }

        await CompleteAsync(Options.OnDelete, OnDeleted);
        StateHasChanged();
    }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _kind = OperationKind.Expense;
        _amount = Operation?.Amount;
        _accountId = Options.AccountId ?? Accounts[0].Id;
        _category = Operation?.Category;
        _mcc = Operation?.Mcc;
        _date = (Operation?.Date ?? Today).ToDateTime(TimeOnly.MinValue);
        _title = Operation?.Title;

        if (Operation is not null)
        {
            LoadAccounts(Operation);
            _isRepayment = RepaymentAccounts.IsRepayment(Operation, Accounts);
        }
    }

    private void LoadAccounts(OperationDetails operation)
    {
        (_kind, _accountId, _targetAccountId) = (operation.Kind, operation.AccountId, operation.TargetAccountId);

        // Доход с чужого счёта и расход на него показаны переводом: вторая сторона известна по номеру.
        if (ExternalNumber is not null)
        {
            _kind = OperationKind.Transfer;
            (_accountId, _targetAccountId) = operation.Kind == OperationKind.Income
                ? (_externalAccount, operation.AccountId)
                : (operation.AccountId, _externalAccount);
        }
    }

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        return CountSameTitleAsync();
    }

    private async Task SelectKindAsync(OperationKind kind, bool isRepayment)
    {
        if (_kind == kind && _isRepayment == isRepayment)
        {
            return;
        }

        // Для погашения счета могли поменяться местами, а остальные виды выбираются от сохранённой операции.
        if (_isRepayment && Operation is not null)
        {
            LoadAccounts(Operation);
        }

        OperationKind previousKind = _kind;
        _kind = kind;
        _isRepayment = isRepayment;
        _failure = null;
        _category = null;
        _isTransferForSameTitle = false;

        // У дохода и расхода счёт один, и он должен быть из списка.
        if (_accountId == _externalAccount)
        {
            _accountId = _targetAccountId ?? Accounts[0].Id;
        }

        // У дохода выбран счёт, куда деньги пришли, и при смене вида он остаётся получателем.
        if (kind == OperationKind.Income && previousKind == OperationKind.Transfer && _targetAccountId is { } targetId && targetId != _externalAccount)
        {
            _accountId = targetId;
        }

        SelectTarget(previousKind);

        await Task.WhenAll(SuggestCategoryAsync(), CountSameTitleAsync(), CountSameTransfersAsync());
    }

    private void SelectTarget(OperationKind previousKind)
    {
        if (_isRepayment)
        {
            (_accountId, _targetAccountId) = RepaymentAccounts.Suggest(Accounts, _accountId, _targetAccountId, Options.ContractAccountId);

            return;
        }

        _targetAccountId = IsTransfer ? _targetAccountId ?? FindOtherAccount() : null;

        if (IsTransfer && previousKind == OperationKind.Income && _targetAccountId is { } sourceId)
        {
            (_accountId, _targetAccountId) = (sourceId, _accountId);
        }
    }

    // Набор операций зависит только от сохранённой операции, поэтому считается один раз.
    private async Task CountSameTransfersAsync()
    {
        if (Options.OnCountSameTransfers is not null && IsTransfer && _sameTransferCount == 0)
        {
            _sameTransferCount = await Options.OnCountSameTransfers();
        }
    }

    private async Task SelectTitleAsync(string? title)
    {
        _title = title;

        await CountSameTitleAsync();
    }

    // Согласие относится к прежнему набору операций, поэтому для другого вида или названия его нужно дать заново.
    private async Task CountSameTitleAsync()
    {
        _sameTitleCounts = [];
        _isForSameTitle = false;

        if (Options.OnCountSameTitle is null || IsTransfer || string.IsNullOrWhiteSpace(_title))
        {
            return;
        }

        (OperationKind kind, string title) = (_kind, _title);
        IReadOnlyList<SameTitleCount> counts = await Options.OnCountSameTitle(kind, title.Trim());

        // Пока ответ шёл, пользователь мог изменить вид операции или название.
        if (kind == _kind && title == _title)
        {
            _sameTitleCounts = counts;
        }
    }

    private async Task SelectMccAsync(string? mcc)
    {
        _mcc = mcc?.Trim();

        await SuggestCategoryAsync();
    }

    // Подставляет категорию по коду, но выбранную пользователем не меняет.
    private async Task SuggestCategoryAsync()
    {
        if (Options.OnFindCategory is null || IsTransfer || !MccCode.IsValid(_mcc) || !CanSuggestCategory())
        {
            return;
        }

        (OperationKind kind, string mcc) = (_kind, _mcc!);
        string? category = await Options.OnFindCategory(kind, mcc);

        // Пока ответ шёл, пользователь мог изменить код, вид операции или выбрать категорию сам.
        if (kind == _kind && mcc == _mcc && CanSuggestCategory())
        {
            _category = category;
            _suggestedCategory = category;
        }
    }

    private bool CanSuggestCategory()
    {
        return string.IsNullOrWhiteSpace(_category) || _category == _suggestedCategory;
    }

    // Вписанное название стоит первым: Enter выбирает его, а не похожую категорию.
    private Task<IEnumerable<string>> FindCategoriesAsync(string? text, CancellationToken cancellationToken)
    {
        IEnumerable<string> names = GetCategoryNames();

        if (!string.IsNullOrWhiteSpace(text))
        {
            names = names
                .Where(name => name.Contains(text.Trim(), StringComparison.CurrentCultureIgnoreCase))
                .OrderByDescending(name => IsSameCategory(name, text));
        }

        return Task.FromResult(IsNewCategory(text) ? names.Prepend(text!.Trim()) : names);
    }

    private Task<IEnumerable<string>> FindMccsAsync(string? text, CancellationToken cancellationToken)
    {
        return Task.FromResult(MccNames.Find(Mccs, text));
    }

    private bool IsNewCategory(string? name)
    {
        return !IsTransfer && !string.IsNullOrWhiteSpace(name) && !GetCategoryNames().Any(known => IsSameCategory(known, name));
    }

    private IEnumerable<string> GetCategoryNames()
    {
        IEnumerable<string> names = Options.Categories.Where(category => category.Kind == _kind).Select(category => category.Name);

        // Категория, созданная прошлой правкой, могла ещё не попасть в список.
        return Operation?.Category is { } own && Operation.Kind == _kind ? names.Union([own], StringComparer.OrdinalIgnoreCase) : names;
    }

    private void SelectAccount(Guid accountId)
    {
        _accountId = accountId;

        if (_targetAccountId == accountId)
        {
            _targetAccountId = _isRepayment ? null : FindOtherAccount();
        }
    }

    private Guid? FindOtherAccount()
    {
        return Accounts.FirstOrDefault(account => account.Id != _accountId)?.Id;
    }

    private async Task SaveAsync()
    {
        _isChecked = true;
        string missingAccount = _isRepayment ? BudgetMudTexts.REPAYMENT_NEEDS_ACCOUNTS : BudgetMudTexts.TRANSFER_NEEDS_ACCOUNTS;
        _failure = IsTransfer && (_targetAccountId is null || _targetAccountId == _accountId) ? Localizer[missingAccount].Value : null;

        if (_isBusy || _amount is null or <= 0 || _date is null || IsMccInvalid || _failure is not null)
        {
            return;
        }

        // Перевод на чужой счёт сохраняется расходом с номером счёта, а с чужого — доходом.
        bool isFromExternal = IsExternal && _accountId == _externalAccount;
        OperationKind externalKind = isFromExternal ? OperationKind.Income : OperationKind.Expense;

        SaveOperationRequest request = new()
        {
            Kind = IsExternal ? externalKind : _kind,
            Amount = _amount.Value,
            Date = DateOnly.FromDateTime(_date.Value),
            AccountId = isFromExternal ? _targetAccountId!.Value : _accountId,
            TargetAccountId = IsExternal ? null : _targetAccountId,
            ExternalAccountNumber = IsExternal ? ExternalNumber : null,
            Category = IsTransfer || string.IsNullOrWhiteSpace(_category) ? null : _category.Trim(),
            Mcc = IsTransfer || string.IsNullOrEmpty(_mcc) ? null : _mcc,
            Title = string.IsNullOrWhiteSpace(_title) ? null : _title.Trim(),
            ApplyCategoryToSameTitle = _isForSameTitle && ChangedCount > 0,
            ApplyTransferToSameTitle = _isTransferForSameTitle && IsBecomingTransfer,
        };

        await CompleteAsync(() => Options.OnSave(request), OnSaved);
    }

    private async Task CompleteAsync(Func<Task<string?>> action, EventCallback onCompleted)
    {
        _isBusy = true;

        try
        {
            _failure = await action();
        }
        finally
        {
            _isBusy = false;
        }

        if (_failure is null)
        {
            await onCompleted.InvokeAsync();
        }
    }

    private static bool IsSameCategory(string name, string other)
    {
        return string.Equals(name, other.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private string? GetError(bool isInvalid, string key)
    {
        return _isChecked && isInvalid ? Localizer[key].Value : null;
    }

    private string GetAccountName(Guid id)
    {
        if (id == _externalAccount && ExternalNumber is not null)
        {
            return Localizer[BudgetMudTexts.EXTERNAL_ACCOUNT, BudgetLabels.GetNumber(Mask.Show(Operation!, nameof(Operation.ExternalAccountNumber))!)];
        }

        return Accounts.FirstOrDefault(account => account.Id == id) is { } found ? Mask.Show(found, nameof(found.Name))! : string.Empty;
    }
}
