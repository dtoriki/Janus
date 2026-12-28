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
public record AccountDetails(
    Guid Id,
    string Name,
    decimal OpeningBalance,
    decimal Balance,
    Bank? Bank = null,
    string? BankAccountDigits = null,
    bool IsClosed = false)
{
    /// <summary>
    /// Возвращает признак того, что на счёте лежат деньги пользователя и остаток входит в общий.
    /// </summary>
    [JsonIgnore]
    public virtual bool IsOwnMoney => true;
}
