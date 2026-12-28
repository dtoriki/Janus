using Dtoriki.Data.Core.Entities;
using Janus.Budget.Contracts;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Запись справочника ценных бумаг, общего для всех пользователей.
/// </summary>
public sealed class SecurityEntity : EntityBase<Guid>
{
    /// <summary>
    /// Возвращает или задаёт код на бирже. Он не повторяется.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт вид бумаги.
    /// </summary>
    public SecurityKind Kind { get; set; }

    /// <summary>
    /// Возвращает или задаёт краткое название.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт полное название.
    /// </summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт международный код ISIN.
    /// </summary>
    public string? Isin { get; set; }

    /// <summary>
    /// Возвращает или задаёт первый день, начиная с которого загружены цены закрытия.
    /// </summary>
    public DateOnly? HistoryFrom { get; set; }

    /// <summary>
    /// Возвращает или задаёт последний день, по который загружены цены закрытия.
    /// </summary>
    public DateOnly? HistoryTill { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SecurityEntity"/>.
    /// </summary>
    public SecurityEntity() : base()
    {
    }
}
