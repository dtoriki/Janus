using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт с остатком. Содержит только то, что есть у счёта любого вида.
/// </summary>
/// <param name="Id">Идентификатор счёта.</param>
/// <param name="Name">Название.</param>
/// <param name="OpeningBalance">Остаток до первой операции, в рублях.</param>
/// <param name="Balance">Остаток на запрошенный день, в рублях. Долг отрицателен.</param>
/// <param name="Bank">Банк, из выписки которого загружены операции, либо <see langword="null"/>.</param>
/// <param name="BankAccountDigits">Последние цифры номера счёта в банке либо <see langword="null"/>, если они не указаны.</param>
/// <param name="IsClosed">Признак закрытого счёта: пользователь им больше не пользуется, а операции по нему сохранены.</param>
[JsonPolymorphic(TypeDiscriminatorPropertyName = AccountKinds.DISCRIMINATOR)]
[JsonDerivedType(typeof(CreditAccountDetails), AccountKinds.CREDIT)]
[JsonDerivedType(typeof(BrokerageAccountDetails), AccountKinds.BROKERAGE)]
[JsonDerivedType(typeof(SavingsAccountDetails), AccountKinds.SAVINGS)]
public record AccountDetails(
    Guid Id,
    [property: NotSensitive] string Name,
    decimal OpeningBalance,
    decimal Balance,
    Bank? Bank = null,
    [property: Sensitive] string? BankAccountDigits = null,
    bool IsClosed = false)
{
    /// <summary>
    /// Возвращает или инициализирует номера договоров, по которым импорт узнаёт счёт, либо <see langword="null"/>, если их нет.
    /// </summary>
    [Sensitive]
    public IReadOnlyList<string>? ContractNumbers { get; init; }

    /// <summary>
    /// Возвращает признак того, что на счёте лежат деньги пользователя, а не банка, и стоимость счёта входит в общий остаток целиком.
    /// </summary>
    [JsonIgnore]
    public virtual bool IsOwnMoney => true;

    /// <summary>
    /// Возвращает стоимость счёта, в рублях: остаток вместе со всем ценным, что есть на счёте.
    /// </summary>
    [JsonIgnore]
    public virtual decimal TotalValue => Balance;

    /// <summary>
    /// Возвращает часть общего остатка, которая лежит на счёте, в рублях.
    /// </summary>
    [JsonIgnore]
    public virtual decimal OwnValue => TotalValue;
}
