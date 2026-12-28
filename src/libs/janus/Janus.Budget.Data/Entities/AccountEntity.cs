using Dtoriki.Data.Core.Entities;
using Janus.Budget.Contracts;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Счёт пользователя в рублях.
/// </summary>
public sealed class AccountEntity : EntityBase<Guid>
{
    /// <summary>
    /// Возвращает или задаёт идентификатор владельца.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Возвращает или задаёт название.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт остаток до первой операции.
    /// </summary>
    public decimal OpeningBalance { get; set; }

    /// <summary>
    /// Возвращает или задаёт банк, из выписки которого загружены операции.
    /// </summary>
    public Bank? Bank { get; set; }

    /// <summary>
    /// Возвращает или задаёт последние цифры номера счёта в банке. По ним счёт узнаётся в следующей выписке.
    /// </summary>
    public string? BankAccountDigits { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак закрытого счёта. Его операции остаются в отчётах.
    /// </summary>
    public bool IsClosed { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountEntity"/>.
    /// </summary>
    public AccountEntity() : base()
    {
    }
}
