using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Окно со всеми данными об операции: счета с остатками до и после неё, строки банка и источник.
/// Поля для правки появляются в том же окне рядом с данными, а на узком экране — над ними. Размер широкого окна при этом не меняется.
/// </summary>
/// <remarks>
/// Пока данные загружаются и если загрузить их не удалось, показано то, что есть в <see cref="Operation"/>.
/// </remarks>
public partial class OperationCardDialog : BudgetComponentBase
{
    private readonly string _formId = $"operation-{Guid.NewGuid():N}";

    private OperationCard? _card;
    private OperationFormOptions? _form;
    private OperationForm? _fields;
    private ElementReference _facts;
    private ElementReference _editor;
    private bool _isFocusMoving;
    private string? _failure;
    private bool _isBusy;

    // После правки операция берётся из загруженных заново данных.
    private OperationDetails Current => _card?.Operation ?? Operation;

    private bool IsRepayment => RepaymentAccounts.IsRepayment(Current, Accounts);

    // Расход ушёл на кредитный счёт, но пользователь ещё не указал, на какой.
    private bool IsUnclear => Current is { Kind: OperationKind.Expense, ExternalAccountNumber: null, IsTrade: false, Category: null, Mcc: null }
        && (_card?.Candidates.Count > 0 || (_card?.ContractAccountId is { } cardId && cardId != Current.AccountId));

    private string KindName => Localizer[(IsRepayment, Current.IsTransfer, Current.Kind) switch
    {
        _ when Current.IsTrade => BudgetMudTexts.TRADE_MONEY,
        (true, _, _) => BudgetMudTexts.REPAYMENT,
        (_, true, _) => BudgetMudTexts.TRANSFER,
        (_, _, OperationKind.Income) => BudgetMudTexts.INCOME,
        _ => BudgetMudTexts.EXPENSE,
    }];

    private string Amount => Current.Kind switch
    {
        OperationKind.Income => MoneyText.FormatChange(Current.Amount),
        OperationKind.Expense => MoneyText.FormatChange(-Current.Amount),
        _ => MoneyText.Format(Current.Amount),
    };

    private (string Label, string Name, string? Note, bool IsUnknown) From => Current.Kind == OperationKind.Income
        ? GetOtherSide(BudgetMudTexts.FIELD_ACCOUNT_FROM)
        : GetAccountSide(BudgetMudTexts.FIELD_ACCOUNT_FROM, Current.AccountId, _card?.Balance);

    private (string Label, string Name, string? Note, bool IsUnknown) To => Current.Kind switch
    {
        OperationKind.Income => GetAccountSide(BudgetMudTexts.FIELD_ACCOUNT_TO, Current.AccountId, _card?.Balance),
        OperationKind.Transfer => GetAccountSide(
            IsRepayment ? BudgetMudTexts.REPAID_CARD : BudgetMudTexts.FIELD_ACCOUNT_TO,
            Current.TargetAccountId!.Value,
            _card?.TargetBalance),
        _ => GetOtherSide(BudgetMudTexts.FIELD_ACCOUNT_TO),
    };

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт операцию.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public OperationDetails Operation { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт все счета пользователя, включая закрытые.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountDetails> Accounts { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт справочник MCC.
    /// </summary>
    [Parameter]
    public IReadOnlyList<MccDetails> Mccs { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт загрузку данных об операции. Она возвращает <see langword="null"/>, если загрузить их не удалось.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<Task<OperationCard?>> OnLoad { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт создание формы. Оно получает операцию и кредитный счёт, указанный раньше для её договора, либо <see langword="null"/>.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<OperationDetails, Guid?, OperationFormOptions> OnEdit { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сохранение операции. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<SaveOperationRequest, Task<string?>> OnSave { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationCardDialog"/>.
    /// </summary>
    public OperationCardDialog()
    {
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _card = await OnLoad();
        _failure = _card is null ? Localizer[BudgetMudTexts.CARD_LOAD_FAILED].Value : null;
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Нажатая кнопка пропала вместе с фокусом, а без него Esc не закрывает окно.
        if (_isFocusMoving)
        {
            _isFocusMoving = false;
            await (_form is null ? _facts : _editor).FocusAsync();
        }
    }

    private void Expand()
    {
        _failure = null;
        _form = OnEdit(Current, _card?.ContractAccountId);
        _isFocusMoving = true;
    }

    private void Collapse()
    {
        _form = null;
        _isFocusMoving = true;
    }

    // Показывает сохранённое. Если операция стала частью другой, показывать нечего, и окно закрывается.
    private async Task RefreshAsync()
    {
        _card = await OnLoad();

        if (_card is null)
        {
            Dialog.Close();

            return;
        }

        Collapse();
    }

    // Называет расход погашением выбранного кредитного счёта.
    private async Task RepayAsync(Guid cardId)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;

        try
        {
            _failure = await OnSave(new SaveOperationRequest()
            {
                Kind = OperationKind.Transfer,
                Date = Current.Date,
                Amount = Current.Amount,
                AccountId = Current.AccountId,
                TargetAccountId = cardId,
                Title = Current.Title,
            });
        }
        finally
        {
            _isBusy = false;
        }

        if (_failure is null)
        {
            await RefreshAsync();
        }
    }

    private (string Label, string Name, string? Note, bool IsUnknown) GetAccountSide(string label, Guid accountId, BalanceStep? balance)
    {
        bool isCredit = RepaymentAccounts.SelectCards(Accounts).Any(card => card.Id == accountId);

        return (Localizer[label], GetAccountName(accountId), balance is null ? null : OperationFacts.GetBalance(Localizer, Mask, balance, isCredit), false);
    }

    // Сторона, которая не счёт пользователя: чужой счёт, магазин или отправитель.
    private (string Label, string Name, string? Note, bool IsUnknown) GetOtherSide(string label)
    {
        if (Current.ExternalAccountNumber is not null)
        {
            return (Localizer[label], Localizer[BudgetMudTexts.UNKNOWN_ACCOUNT], OperationFacts.FormatNumber(Mask.Show(Current, nameof(Current.ExternalAccountNumber))), true);
        }

        if (IsUnclear)
        {
            return (Localizer[label], Localizer[BudgetMudTexts.NOT_SPECIFIED], null, true);
        }

        // Без названия операция подписана категорией.
        string? category = Current.Title is null || Current.Category is null ? null : Localizer[BudgetMudTexts.CATEGORY_NOTE, Current.Category].Value;

        return (Localizer[label], BudgetLabels.GetOperation(Localizer, Mask, Current), category, false);
    }

    private string GetAccountName(Guid id)
    {
        AccountDetails? account = Accounts.FirstOrDefault(account => account.Id == id);

        if (account is null)
        {
            return string.Empty;
        }

        string name = Mask.Show(account, nameof(account.Name))!;

        return account.BankAccountDigits is null ? name : $"{name} ··{Mask.Show(account, nameof(account.BankAccountDigits))}";
    }
}
