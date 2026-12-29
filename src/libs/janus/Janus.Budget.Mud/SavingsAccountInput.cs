using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/// <summary>
/// Условия накопительного счёта, которые пользователь вводит в форме: способ начисления процентов и ставки.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class SavingsAccountInput : AccountKindInput
{
    private const string RATE_FORMAT = "0.##";

    private decimal? _limit;
    private bool _isLimitTouched;

    private bool HasLimit => Limit > 0;

    /// <summary>
    /// Возвращает или задаёт остаток, на который начисляются проценты, либо <see langword="null"/>, если он ещё не выбран.
    /// </summary>
    public InterestBasis? Basis { get; set; }

    /// <summary>
    /// Возвращает признак того, что счёт уже создан и способ начисления не меняется.
    /// </summary>
    public bool IsBasisFixed { get; }

    /// <summary>
    /// Возвращает или задаёт введённую ставку в процентах годовых. Пустая означает ставку последней выплаты.
    /// </summary>
    public string? RateText { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму, до которой действует ставка. Ноль означает, что предела нет, <see langword="null"/> — поле не заполняли или сумма введена с ошибкой.
    /// </summary>
    public decimal? Limit
    {
        get => _limit;
        set
        {
            _limit = value;
            _isLimitTouched = true;
        }
    }

    /// <summary>
    /// Возвращает или задаёт введённую ставку для денег сверх предела.
    /// </summary>
    public string? BaseRateText { get; set; }

    /// <summary>
    /// Возвращает признак того, что ставка введена. Без неё предел и ставка сверх него не нужны.
    /// </summary>
    public bool HasRate => !string.IsNullOrWhiteSpace(RateText);

    /// <summary>
    /// Возвращает признак того, что способ начисления не выбран.
    /// </summary>
    public bool IsBasisMissing => Basis is null;

    /// <summary>
    /// Возвращает признак того, что ставка введена с ошибкой.
    /// </summary>
    public bool IsRateInvalid => HasRate && ParseRate(RateText) is null or 0;

    /// <summary>
    /// Возвращает признак того, что предел введён с ошибкой или не указан, хотя есть ставка сверх него.
    /// </summary>
    public bool IsLimitInvalid => HasRate
        && ((_isLimitTouched && Limit is null) || Limit < 0 || (!HasLimit && !string.IsNullOrWhiteSpace(BaseRateText)));

    /// <summary>
    /// Возвращает признак того, что ставка сверх предела введена с ошибкой или не указана, хотя предел есть.
    /// </summary>
    public bool IsBaseRateInvalid => HasRate && HasLimit && ParseRate(BaseRateText) is null;

    /// <inheritdoc/>
    public override bool IsInvalid => IsBasisMissing || IsRateInvalid || IsLimitInvalid || IsBaseRateInvalid;

    internal override string? Kind => AccountKinds.SAVINGS;

    internal override string NameLabel => BudgetMudTexts.KIND_SAVINGS;

    internal override string SuggestedName => BudgetMudTexts.NAME_SAVINGS;

    internal override string DataNeeded => IsBasisMissing ? BudgetMudTexts.IMPORT_STATUS_BASIS : base.DataNeeded;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountInput"/> без условий.
    /// </summary>
    public SavingsAccountInput() : base()
    {
    }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountInput"/> условиями существующего счёта.
    /// </summary>
    /// <param name="account">Накопительный счёт.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="account"/> равен <see langword="null"/>.</exception>
    public SavingsAccountInput(SavingsAccountDetails account) : base()
    {
        ArgumentNullException.ThrowIfNull(account);

        Basis = account.Basis;
        IsBasisFixed = true;
        RateText = FormatRate(account.Rate);
        BaseRateText = FormatRate(account.BaseRate);
        _limit = account.RateLimit;
    }

    /// <summary>
    /// Создаёт запрос с условиями накопительного счёта. Предел и ставка сверх него попадают в него, только если указаны вместе со ставкой.
    /// </summary>
    /// <param name="balance">Остаток счёта.</param>
    /// <param name="today">Сегодняшний день пользователя.</param>
    /// <returns>Запрос накопительного счёта, общие данные в нём не заполнены.</returns>
    public override SaveAccountRequest CreateRequest(decimal balance, DateOnly today)
    {
        bool hasLimit = HasRate && HasLimit;

        return new SaveSavingsAccountRequest()
        {
            Basis = Basis ?? InterestBasis.DailyBalance,
            Rate = ParseRate(RateText),
            RateLimit = hasLimit ? Limit : null,
            BaseRate = hasLimit ? ParseRate(BaseRateText) : null,
        };
    }

    // Тысяч в ставке не бывает, поэтому запятая и точка на любом языке отделяют доли процента.
    private static decimal? ParseRate(string? text)
    {
        string digits = string.Concat((text ?? string.Empty).Where(symbol => symbol != '%' && !char.IsWhiteSpace(symbol))).Replace(',', '.');
        bool isParsed = decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal rate);

        return isParsed && rate <= BudgetLimits.RATE_MAX && rate.Scale <= BudgetLimits.AMOUNT_SCALE ? rate : null;
    }

    private static string? FormatRate(decimal? rate)
    {
        return rate?.ToString(RATE_FORMAT, CultureInfo.CurrentCulture);
    }
}
