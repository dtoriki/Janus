namespace Janus.Budget.Contracts;

/// <summary>
/// Помечает поле, по которому можно узнать человека, счёт или операцию. В режиме маски его значение не показывается.
/// </summary>
/// <remarks>
/// Суммы типа <see cref="decimal"/> чувствительны всегда, и помечать их не нужно.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SensitiveAttribute : Attribute
{
    /// <summary>
    /// Возвращает или инициализирует имя свойства того же объекта, при котором значение можно показать:
    /// если оно заполнено или равно <see langword="true"/>. <see langword="null"/> — значение скрывается всегда.
    /// </summary>
    public string? VisibleWith { get; init; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SensitiveAttribute"/>.
    /// </summary>
    public SensitiveAttribute()
    {
    }
}
