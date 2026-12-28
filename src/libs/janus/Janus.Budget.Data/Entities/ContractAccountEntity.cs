namespace Janus.Budget.Data.Entities;

/// <summary>
/// Кредитный счёт, который пользователь указал для договора с банком.
/// </summary>
public sealed class ContractAccountEntity
{
    /// <summary>
    /// Возвращает или задаёт идентификатор владельца.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Возвращает или задаёт номер договора.
    /// </summary>
    public string ContractNumber { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт счёт, долг которого погашают по этому договору.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ContractAccountEntity"/>.
    /// </summary>
    public ContractAccountEntity()
    {
    }
}
