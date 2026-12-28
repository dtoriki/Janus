using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Данные нового или изменяемого счёта. Содержит только то, что есть у счёта любого вида.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = AccountKinds.DISCRIMINATOR)]
[JsonDerivedType(typeof(SaveCreditAccountRequest), AccountKinds.CREDIT)]
[JsonDerivedType(typeof(SaveBrokerageAccountRequest), AccountKinds.BROKERAGE)]
public record SaveAccountRequest
{
    /// <summary>
    /// Возвращает или инициализирует название счёта.
    /// </summary>
    [Required]
    [StringLength(BudgetLimits.ACCOUNT_NAME_MAX_LENGTH)]
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Возвращает или инициализирует остаток до первой операции, в рублях. Долг отрицателен.
    /// </summary>
    public decimal OpeningBalance { get; init; }

    /// <summary>
    /// Возвращает или инициализирует банк, в котором открыт счёт, либо <see langword="null"/>.
    /// </summary>
    public Bank? Bank { get; init; }

    /// <summary>
    /// Возвращает или инициализирует последние цифры номера счёта в банке либо <see langword="null"/>. Без банка они не указываются.
    /// </summary>
    [StringLength(BudgetLimits.BANK_ACCOUNT_DIGITS_MAX_LENGTH)]
    public string? BankAccountDigits { get; init; }
}
