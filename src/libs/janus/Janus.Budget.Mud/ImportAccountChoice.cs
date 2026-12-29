using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/*
 * Счёт из выписки и то, что пользователь для него выбрал: счёт в Janus, вид, сумма и данные вида.
 * IsCounterparty — у счёта известен только номер: на него переводили деньги или с него их получали.
 */
internal sealed class ImportAccountChoice
{
    private readonly IReadOnlyList<AccountDetails> _accounts;
    private AccountKindInputs _kinds = new();
    private decimal? _amount;
    private bool _isAmountTouched;

    public static readonly Guid NewAccount = Guid.Empty;
    public static readonly Guid SkippedAccount = Guid.AllBitsSet;

    public StatementAccount Source { get; }

    public bool IsCounterparty { get; }

    public Guid TargetId { get; private set; }

    public string? Name { get; set; }

    public string? Contracts { get; set; }

    public IReadOnlyList<AccountKindInput> Kinds => _kinds.All;

    // Введённая сумма при смене вида остаётся прежней: её вводили, глядя на поле, а не на знак остатка.
    public AccountKindInput Kind
    {
        get => _kinds.Selected;
        set => _kinds.Selected = value;
    }

    // Смысл суммы зависит от вида: у кредитного счёта это долг, у брокерского — свободные деньги, у обычного — остаток.
    public decimal? Amount
    {
        get => _amount;
        set
        {
            _amount = value;
            _isAmountTouched = true;
        }
    }

    public AccountDetails? Account => _accounts.FirstOrDefault(account => account.Id == TargetId);

    public bool IsNew => TargetId == NewAccount;

    public bool IsSkipped => TargetId == SkippedAccount;

    public bool IsCredit => Kind == _kinds.Credit;

    // У существующего счёта сумму можно не вводить: тогда остаётся прежний остаток.
    public decimal? Balance => Kind.ConvertAmount(Amount) ?? (_isAmountTouched ? null : Account?.Balance);

    public bool IsNameMissing => IsNew && string.IsNullOrWhiteSpace(Name);

    // В выписке остатка нет. Без него новый счёт показывал бы только разницу пополнений и списаний.
    public bool IsAmountInvalid => !IsSkipped && Amount is null && (IsNew || _isAmountTouched);

    public bool IsContractsInvalid => !IsSkipped && !ContractNumbersText.IsValid(Contracts);

    public bool IsInvalid => IsNameMissing || IsAmountInvalid || IsContractsInvalid || (!IsSkipped && Kind.IsInvalid);

    public bool IsFilled => !IsSkipped && !IsInvalid;

    // Что с карточкой: заполнена, пропущена или чего в ней не хватает в первую очередь.
    public string Status => this switch
    {
        { IsSkipped: true } => IsCounterparty ? BudgetMudTexts.IMPORT_STATUS_NUMBER : BudgetMudTexts.IMPORT_STATUS_SKIPPED,
        { IsNameMissing: true } => BudgetMudTexts.IMPORT_STATUS_NAME,
        { IsAmountInvalid: true } => Kind.AmountNeeded,
        { Kind.IsInvalid: true } => Kind.DataNeeded,
        { IsInvalid: true } => BudgetMudTexts.IMPORT_STATUS_CHECK,
        _ => BudgetMudTexts.IMPORT_STATUS_FILLED,
    };

    // На выбранный счёт эту выписку ещё не загружали, но на нём могут быть операции, введённые вручную.
    public bool IsFirstImport => !IsNew && !IsSkipped && TargetId != Source.AccountId;

    // Вид существующего счёта выбрал пользователь, поэтому по выписке он не меняется, а только подсказывается.
    public AccountKindInput? SuggestedKind => IsNew || IsSkipped || Kind.Kind == Source.Kind ? null : FindSourceKind();

    public string AmountHint => IsNew ? Kind.NewImportHint : Kind.ExistingImportHint;

    public string AmountError => IsNew ? Kind.NewImportError : BudgetMudTexts.BALANCE_ERROR;

    // name нужно счёту, от которого известен только номер.
    public ImportAccountChoice(StatementAccount source, IReadOnlyList<AccountDetails> accounts, bool isCounterparty = false, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(accounts);

        Source = source;
        IsCounterparty = isCounterparty;
        _accounts = accounts;
        name ??= source.Name;
        Name = name.Length > BudgetLimits.ACCOUNT_NAME_MAX_LENGTH ? name[..BudgetLimits.ACCOUNT_NAME_MAX_LENGTH] : name;

        // Чужой ли это счёт, по номеру не видно. Счёт известного вида, скорее всего, свой, поэтому его предлагается создать.
        bool isUnknown = isCounterparty && source.Kind is null;
        SelectTarget(accounts.Any(account => account.Id == source.AccountId) ? source.AccountId!.Value : isUnknown ? SkippedAccount : NewAccount);
    }

    // Введённое относилось к прежнему счёту, поэтому поля начинаются заново.
    public void SelectTarget(Guid id)
    {
        TargetId = id;
        _amount = null;
        _isAmountTouched = false;
        _kinds = new AccountKindInputs(Account, Source.Settings);
        Kind = Account is null ? FindSourceKind() ?? Kind : Kind;
        Contracts = FindContracts();
    }

    public ImportAccountRequest CreateRequest(DateOnly today)
    {
        return new ImportAccountRequest()
        {
            Number = Source.Number,
            AccountId = IsNew ? null : TargetId,
            Name = IsNew ? Name?.Trim() : null,
            Balance = Kind.ConvertAmount(Amount),
            Settings = CreateSettings(today),
            ContractNumbers = CreateContracts(),
        };
    }

    // Прежние договоры не передаются: null оставляет их без изменений.
    private string[]? CreateContracts()
    {
        string[] numbers = ContractNumbersText.Parse(Contracts);

        return numbers.SequenceEqual(Account?.ContractNumbers ?? []) ? null : numbers;
    }

    // Обычный вид передаётся, только если до загрузки счёт был другого вида.
    private SaveAccountRequest? CreateSettings(DateOnly today)
    {
        return Kind.Kind is not null || new AccountKindInputs(Account).Selected.Kind is not null
            ? Kind.CreateRequest(Balance ?? 0, today) with { Name = Account?.Name ?? Name!.Trim() }
            : null;
    }

    // У счёта для инвестиций банк вместо двадцати цифр может назвать номер договора. Он подставляется, если не указан у другого счёта.
    private string FindContracts()
    {
        if (Account?.ContractNumbers is { Count: > 0 } numbers)
        {
            return ContractNumbersText.Format(numbers);
        }

        bool isContract = Source.Number.Length != BudgetLimits.BANK_ACCOUNT_NUMBER_LENGTH
            && ContractNumber.IsValid(Source.Number)
            && !_accounts.Any(account => account.ContractNumbers?.Contains(Source.Number) == true);

        return isContract ? Source.Number : string.Empty;
    }

    private AccountKindInput? FindSourceKind()
    {
        return Source.Kind is null ? null : Kinds.FirstOrDefault(kind => kind.Kind == Source.Kind);
    }
}
