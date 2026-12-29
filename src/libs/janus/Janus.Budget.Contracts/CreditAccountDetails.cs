using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Кредитный счёт: лимит и беспроцентный период нынешнего долга. Лимит в остаток не входит.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed record CreditAccountDetails : AccountDetails
{
    /// <summary>
    /// Возвращает или инициализирует кредитный лимит в рублях.
    /// </summary>
    public decimal Limit { get; init; }

    /// <summary>
    /// Возвращает или инициализирует длину беспроцентного периода в днях либо <see langword="null"/>, если она не указана.
    /// </summary>
    [NotSensitive]
    public int? GraceDays { get; init; }

    /// <summary>
    /// Возвращает или инициализирует день, в который появился нынешний долг, либо <see langword="null"/>,
    /// если долга нет или он появился до первой операции.
    /// </summary>
    public DateOnly? DebtSince { get; init; }

    /// <summary>
    /// Возвращает или инициализирует последний день беспроцентного периода либо <see langword="null"/>, если долга нет или день неизвестен.
    /// </summary>
    public DateOnly? GraceEndsOn { get; init; }

    /// <summary>
    /// Возвращает или инициализирует признак того, что последний день указал пользователь, а не вычислил сервер.
    /// </summary>
    public bool IsGraceEndManual { get; init; }

    /// <inheritdoc/>
    [JsonIgnore]
    public override bool IsOwnMoney => false;

    /// <inheritdoc/>
    [JsonIgnore]
    public override decimal OwnValue => Math.Max(0, Balance);

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountDetails"/>.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="name">Название.</param>
    /// <param name="openingBalance">Остаток до первой операции, в рублях.</param>
    /// <param name="balance">Остаток на запрошенный день, в рублях.</param>
    /// <param name="bank">Банк либо <see langword="null"/>.</param>
    /// <param name="bankAccountDigits">Последние цифры номера счёта в банке либо <see langword="null"/>.</param>
    /// <param name="isClosed">Признак закрытого счёта.</param>
    [JsonConstructor]
    public CreditAccountDetails(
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
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountDetails"/> общими данными счёта.
    /// </summary>
    /// <param name="account">Счёт, данные которого нужно скопировать.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="account"/> равен <see langword="null"/>.</exception>
    public CreditAccountDetails(AccountDetails account)
        : base(account ?? throw new ArgumentNullException(nameof(account)))
    {
    }
}
