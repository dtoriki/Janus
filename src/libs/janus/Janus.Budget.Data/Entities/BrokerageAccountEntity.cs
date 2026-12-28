using Dtoriki.Data.Core.Entities;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Признак брокерского счёта. Идентификатор совпадает с идентификатором <see cref="AccountEntity"/>.
/// </summary>
public sealed class BrokerageAccountEntity : EntityBase<Guid>
{
    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BrokerageAccountEntity"/>.
    /// </summary>
    public BrokerageAccountEntity() : base()
    {
    }
}
