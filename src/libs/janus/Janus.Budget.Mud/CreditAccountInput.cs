using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;

namespace Janus.Budget.Mud;

/// <summary>
/// Условия кредита, которые пользователь вводит в форме счёта. В поле суммы он вводит долг.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class CreditAccountInput : AccountKindInput
{
    /// <summary>
    /// Возвращает или задаёт кредитный лимит. <see langword="null"/> — поле пустое или сумма введена с ошибкой.
    /// </summary>
    public decimal? Limit { get; set; }

    /// <summary>
    /// Возвращает или задаёт длину беспроцентного периода в днях либо <see langword="null"/>, если она не указана.
    /// </summary>
    public int? GraceDays { get; set; }

    /// <summary>
    /// Возвращает или задаёт последний день без процентов, указанный вручную, либо <see langword="null"/>, если его нужно вычислить.
    /// </summary>
    public DateTime? GraceEndsOn { get; set; }

    /// <summary>
    /// Возвращает признак того, что лимит не указан или не больше нуля.
    /// </summary>
    public bool IsLimitInvalid => Limit is null or <= 0;

    /// <summary>
    /// Возвращает признак того, что длина периода выходит за допустимые границы.
    /// </summary>
    public bool IsGraceDaysInvalid => GraceDays is < 1 or > BudgetLimits.GRACE_MAX_DAYS;

    /// <inheritdoc/>
    public override bool IsInvalid => IsLimitInvalid || IsGraceDaysInvalid;

    internal override string? Kind => AccountKinds.CREDIT;

    internal override string NameLabel => BudgetMudTexts.KIND_CREDIT;

    internal override string SuggestedName => BudgetMudTexts.NAME_CREDIT_CARD;

    internal override string AmountLabel => BudgetMudTexts.FIELD_CREDIT_DEBT;

    internal override string AmountHint => BudgetMudTexts.CREDIT_DEBT_HINT;

    internal override string NewImportHint => BudgetMudTexts.IMPORT_DEBT_NEW;

    internal override string ExistingImportHint => BudgetMudTexts.IMPORT_DEBT_EXISTING;

    internal override string NewImportError => BudgetMudTexts.BALANCE_ERROR;

    internal override string AmountNeeded => BudgetMudTexts.IMPORT_STATUS_DEBT;

    internal override string DataNeeded => IsLimitInvalid ? BudgetMudTexts.IMPORT_STATUS_LIMIT : base.DataNeeded;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountInput"/> без условий.
    /// </summary>
    public CreditAccountInput() : base()
    {
    }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountInput"/> условиями существующего счёта.
    /// </summary>
    /// <param name="account">Кредитный счёт.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="account"/> равен <see langword="null"/>.</exception>
    public CreditAccountInput(CreditAccountDetails account) : base()
    {
        ArgumentNullException.ThrowIfNull(account);

        Limit = account.Limit;
        GraceDays = account.GraceDays;
        GraceEndsOn = account.IsGraceEndManual ? account.GraceEndsOn?.ToDateTime(TimeOnly.MinValue) : null;
    }

    /// <summary>
    /// Переводит долг в остаток счёта и обратно: они отличаются только знаком.
    /// </summary>
    /// <param name="amount">Долг либо остаток счёта.</param>
    /// <returns>Остаток счёта либо долг. <see langword="null"/>, если сумма не введена.</returns>
    public override decimal? ConvertAmount(decimal? amount)
    {
        return -amount;
    }

    /// <summary>
    /// Создаёт запрос с условиями кредита. Последний день без процентов попадает в него, только если есть долг.
    /// </summary>
    /// <param name="balance">Остаток счёта.</param>
    /// <param name="today">Сегодняшний день пользователя.</param>
    /// <returns>Запрос кредитного счёта, общие данные в нём не заполнены.</returns>
    public override SaveAccountRequest CreateRequest(decimal balance, DateOnly today)
    {
        return new SaveCreditAccountRequest()
        {
            Limit = Limit ?? 0,
            GraceDays = GraceDays,
            GraceEndsOn = balance < 0 && GraceEndsOn is not null ? DateOnly.FromDateTime(GraceEndsOn.Value) : null,
            Today = today,
        };
    }
}
