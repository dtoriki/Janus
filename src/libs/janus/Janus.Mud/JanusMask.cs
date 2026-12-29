namespace Janus.Mud;

/// <summary>
/// Маска чувствительных данных: решает, показать значение или заменить его.
/// </summary>
/// <remarks>
/// Вместо скрытого значения стоит <see cref="MASK"/>, поэтому настоящий текст на страницу не попадает.
/// Компонент <see cref="Components.JanusMaskedText"/> выводит эту отметку размытым словом.
/// В подсказках и других атрибутах, где размытие невозможно, видны сами точки.
/// </remarks>
/// <exception cref="ArgumentNullException"/>
public sealed class JanusMask
{
    /// <summary>
    /// Отметка, которая стоит на месте скрытого значения. Её длина не зависит от значения.
    /// </summary>
    public const string MASK = "••••";

    /// <summary>
    /// Возвращает маску, при которой значения видны.
    /// </summary>
    public static JanusMask Visible { get; } = new(isHidden: false);

    /// <summary>
    /// Возвращает маску, при которой значения скрыты.
    /// </summary>
    public static JanusMask Hidden { get; } = new(isHidden: true);

    /// <summary>
    /// Возвращает признак того, что значения скрыты.
    /// </summary>
    public bool IsHidden { get; }

    // Состояний только два, поэтому экземпляры создаются один раз.
    private JanusMask(bool isHidden)
    {
        IsHidden = isHidden;
    }

    /// <summary>
    /// Заменяет значение отметкой, если значения скрыты.
    /// </summary>
    /// <param name="value">Чувствительное значение.</param>
    /// <returns>Само значение либо <see cref="MASK"/>.</returns>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="value"/> равен <see langword="null"/>.</exception>
    public string Protect(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return IsHidden ? MASK : value;
    }
}
