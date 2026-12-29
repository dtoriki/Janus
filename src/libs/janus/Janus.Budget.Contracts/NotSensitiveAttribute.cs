namespace Janus.Budget.Contracts;

/// <summary>
/// Помечает поле, которое видно и в режиме маски.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotSensitiveAttribute : Attribute
{
    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="NotSensitiveAttribute"/>.
    /// </summary>
    public NotSensitiveAttribute()
    {
    }
}
