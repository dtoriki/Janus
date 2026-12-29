using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Накопительный счёт: условия начисления процентов, полученные и ожидаемые проценты.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed record SavingsAccountDetails : AccountDetails
{
    /// <summary>
    /// Возвращает или инициализирует остаток, на который начисляются проценты.
    /// </summary>
    public InterestBasis Basis { get; init; }

    /// <summary>
    /// Возвращает или инициализирует ставку в процентах годовых, указанную пользователем, либо <see langword="null"/>, если действует ставка последней выплаты.
    /// </summary>
    [NotSensitive]
    public decimal? Rate { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму в рублях, до которой действует <see cref="Rate"/>, либо <see langword="null"/>, если предела нет.
    /// </summary>
    public decimal? RateLimit { get; init; }

    /// <summary>
    /// Возвращает или инициализирует ставку в процентах годовых для денег сверх <see cref="RateLimit"/> либо <see langword="null"/>, если предела нет.
    /// </summary>
    [NotSensitive]
    public decimal? BaseRate { get; init; }

    /// <summary>
    /// Возвращает или инициализирует последнюю выплату процентов либо <see langword="null"/>, если выплат в выписках не было.
    /// </summary>
    public InterestPayment? LastPayment { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму всех выплат процентов из выписок, в рублях.
    /// </summary>
    public decimal InterestTotal { get; init; }

    /// <summary>
    /// Возвращает или инициализирует ставку в процентах годовых, по которой ожидаются проценты: указанную пользователем или итоговую из последних выплат.
    /// <see langword="null"/>, если ставка неизвестна.
    /// </summary>
    [NotSensitive]
    public decimal? CurrentRate { get; init; }

    /// <summary>
    /// Возвращает или инициализирует проценты, которые ожидаются в конце месяца запрошенного дня, если остаток не изменится, в рублях.
    /// <see langword="null"/>, если ставка неизвестна или проценты за этот месяц уже выплачены.
    /// </summary>
    public decimal? ExpectedInterest { get; init; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountDetails"/>.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="name">Название.</param>
    /// <param name="openingBalance">Остаток до первой операции, в рублях.</param>
    /// <param name="balance">Остаток на запрошенный день, в рублях.</param>
    /// <param name="bank">Банк либо <see langword="null"/>.</param>
    /// <param name="bankAccountDigits">Последние цифры номера счёта в банке либо <see langword="null"/>.</param>
    /// <param name="isClosed">Признак закрытого счёта.</param>
    [JsonConstructor]
    public SavingsAccountDetails(
        Guid id,
        string name,
        decimal openingBalance,
        decimal balance,
        Bank? bank = null,
        string? bankAccountDigits = null,
        bool isClosed = false)
        : base(id, name, openingBalance, balance, bank, bankAccountDigits, isClosed)
    {
    }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountDetails"/> общими данными счёта.
    /// </summary>
    /// <param name="account">Счёт, данные которого нужно скопировать.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="account"/> равен <see langword="null"/>.</exception>
    public SavingsAccountDetails(AccountDetails account)
        : base(account ?? throw new ArgumentNullException(nameof(account)))
    {
    }
}
