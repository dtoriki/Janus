using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using Janus.Budget.Contracts;
using Janus.Mud;

namespace Janus.Budget.Mud;

/// <summary>
/// Читает поля данных бюджета с учётом маски. Чувствительное поле узнаётся по отметке <see cref="SensitiveAttribute"/>.
/// </summary>
/// <remarks>
/// Поле без отметки считается чувствительным.
/// </remarks>
public static class SensitiveFields
{
    // Отметки читаются для каждой строки списков, поэтому каждое поле разбирается один раз.
    private static readonly ConcurrentDictionary<(Type Type, string Name), Field> _fields = new();

    private sealed record Field(PropertyInfo Property, bool IsSensitive, PropertyInfo? VisibleWith);

    extension(JanusMask mask)
    {
        /// <summary>
        /// Возвращает текст поля либо <see cref="JanusMask.MASK"/>, если поле чувствительное, а значения скрыты.
        /// </summary>
        /// <param name="item">Объект с данными.</param>
        /// <param name="property">Имя свойства, его задаёт <c>nameof</c>.</param>
        /// <returns>Текст для показа либо <see langword="null"/>, если поле пустое.</returns>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="item"/> или <paramref name="property"/> равен <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">Выбрасывается, если такого свойства у объекта нет.</exception>
        public string? Show(object item, string property)
        {
            object? value = GetField(item, property).Property.GetValue(item);
            string? text = value is null ? null : Convert.ToString(value, CultureInfo.CurrentCulture);

            return string.IsNullOrEmpty(text) || !IsSensitive(item, property) ? text : mask.Protect(text);
        }
    }

    /// <summary>
    /// Определяет, скрывает ли маска это поле.
    /// </summary>
    /// <param name="item">Объект с данными.</param>
    /// <param name="property">Имя свойства, его задаёт <c>nameof</c>.</param>
    /// <returns><see langword="true"/>, если поле чувствительное.</returns>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="item"/> или <paramref name="property"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Выбрасывается, если такого свойства у объекта нет.</exception>
    public static bool IsSensitive(object item, string property)
    {
        Field field = GetField(item, property);

        return field.IsSensitive && (field.VisibleWith?.GetValue(item) is null or false);
    }

    private static Field GetField(object item, string property)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(property);

        return _fields.GetOrAdd((item.GetType(), property), key =>
        {
            PropertyInfo info = GetProperty(key.Type, key.Name);
            string? visibleWith = info.GetCustomAttribute<SensitiveAttribute>()?.VisibleWith;

            return new Field(
                info,
                info.GetCustomAttribute<NotSensitiveAttribute>() is null,
                visibleWith is null ? null : GetProperty(key.Type, visibleWith));
        });
    }

    private static PropertyInfo GetProperty(Type type, string name)
    {
        return type.GetProperty(name) ?? throw new ArgumentException($"У типа {type.Name} нет свойства {name}.", nameof(name));
    }
}
