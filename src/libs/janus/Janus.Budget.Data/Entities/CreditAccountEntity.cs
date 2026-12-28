using Dtoriki.Data.Core.Entities;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Данные кредитного счёта, которых нет у счетов других видов. Идентификатор совпадает с идентификатором <see cref="AccountEntity"/>.
/// </summary>
public sealed class CreditAccountEntity : EntityBase<Guid>
{
    /// <summary>
    /// Возвращает или задаёт кредитный лимит.
    /// </summary>
    public decimal Limit { get; set; }

    /// <summary>
    /// Возвращает или задаёт длину беспроцентного периода в днях.
    /// </summary>
    public int? GraceDays { get; set; }

    /// <summary>
    /// Возвращает или задаёт последний день беспроцентного периода, указанный пользователем.
    /// </summary>
    public DateOnly? GraceEndsOn { get; set; }

    /// <summary>
    /// Возвращает или задаёт день, в который пользователь указал <see cref="GraceEndsOn"/>.
    /// К долгу, появившемуся позже, указанный день не относится.
    /// </summary>
    public DateOnly? GraceEndSetOn { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditAccountEntity"/>.
    /// </summary>
    public CreditAccountEntity() : base()
    {
    }
}
