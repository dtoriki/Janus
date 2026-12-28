using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Брокерский счёт. Остаток — свободные деньги, стоимость бумаг указана отдельно.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed record BrokerageAccountDetails : AccountDetails
{
    /// <summary>
    /// Возвращает или инициализирует стоимость бумаг по последним ценам, в рублях.
    /// </summary>
    public decimal SecuritiesValue { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму, потраченную на бумаги, которые сейчас на счёте, вместе с комиссиями, в рублях.
    /// </summary>
    public decimal SecuritiesCost { get; init; }

    /// <summary>
    /// Возвращает или инициализирует комиссии за покупку этих бумаг, в рублях. Они уже входят в <see cref="SecuritiesCost"/>.
    /// </summary>
    public decimal SecuritiesFees { get; init; }

    /// <summary>
    /// Возвращает или инициализирует изменение стоимости бумаг с конца предыдущего торгового дня, в рублях.
    /// </summary>
    public decimal DayChange { get; init; }

    /// <summary>
    /// Возвращает или инициализирует деньги и бумаги, которые пришли на счёт со стороны, в рублях.
    /// </summary>
    public decimal Deposited { get; init; }

    /// <summary>
    /// Возвращает или инициализирует деньги и бумаги, которые ушли со счёта, в рублях.
    /// </summary>
    public decimal Withdrawn { get; init; }

    /// <summary>
    /// Возвращает или инициализирует заработанное за всё время, в рублях: доходы за вычетом расходов, прибыль от продаж и прибыль бумаг, которые сейчас на счёте.
    /// </summary>
    public decimal Earned { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму сделок, деньги за которые есть среди операций, а самих сделок нет, в рублях. Прибыль от них неизвестна.
    /// </summary>
    public decimal UnknownTrades { get; init; }

    /// <summary>
    /// Возвращает или инициализирует время самой поздней из цен либо <see langword="null"/>, если цен нет.
    /// </summary>
    public DateTimeOffset? PricedAt { get; init; }

    /// <inheritdoc/>
    [JsonIgnore]
    public override decimal TotalValue => Balance + SecuritiesValue;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageAccountDetails"/>.
    /// </summary>
    /// <param name="id">Идентификатор счёта.</param>
    /// <param name="name">Название.</param>
    /// <param name="openingBalance">Свободные деньги до первой операции и сделки, в рублях.</param>
    /// <param name="balance">Свободные деньги на запрошенный день, в рублях.</param>
    /// <param name="bank">Банк либо <see langword="null"/>.</param>
    /// <param name="bankAccountDigits">Последние цифры номера счёта в банке либо <see langword="null"/>.</param>
    /// <param name="isClosed">Признак закрытого счёта.</param>
    [JsonConstructor]
    public BrokerageAccountDetails(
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
    /// Инициализирует новый экземпляр класса <see cref="BrokerageAccountDetails"/> общими данными счёта.
    /// </summary>
    /// <param name="account">Счёт, данные которого нужно скопировать.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="account"/> равен <see langword="null"/>.</exception>
    public BrokerageAccountDetails(AccountDetails account)
        : base(account ?? throw new ArgumentNullException(nameof(account)))
    {
    }
}
