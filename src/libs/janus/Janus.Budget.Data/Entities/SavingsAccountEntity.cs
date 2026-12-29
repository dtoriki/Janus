using Dtoriki.Data.Core.Entities;
using Janus.Budget.Contracts;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Данные накопительного счёта, которых нет у счетов других видов. Идентификатор совпадает с идентификатором <see cref="AccountEntity"/>.
/// </summary>
public sealed class SavingsAccountEntity : EntityBase<Guid>
{
    /// <summary>
    /// Возвращает или задаёт остаток, на который начисляются проценты.
    /// </summary>
    public InterestBasis Basis { get; set; }

    /// <summary>
    /// Возвращает или задаёт ставку в процентах годовых, указанную пользователем.
    /// </summary>
    public decimal? Rate { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму, до которой действует <see cref="Rate"/>.
    /// </summary>
    public decimal? RateLimit { get; set; }

    /// <summary>
    /// Возвращает или задаёт ставку в процентах годовых для денег сверх <see cref="RateLimit"/>.
    /// </summary>
    public decimal? BaseRate { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsAccountEntity"/>.
    /// </summary>
    public SavingsAccountEntity() : base()
    {
    }
}
