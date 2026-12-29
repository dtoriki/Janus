using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Mud.Components;

/// <summary>
/// Поле ввода чувствительного значения. Если значения скрыты, введённое видно, только пока поле в фокусе.
/// </summary>
public partial class JanusMaskedField : ComponentBase
{
    private const int DEFAULT_MAX_LENGTH = 524288;

    private bool _isFocused;

    private string? ShownValue => _isFocused || string.IsNullOrEmpty(Value) ? Value : Mask.Protect(Value);

    /// <summary>
    /// Возвращает или задаёт действующую маску.
    /// </summary>
    [CascadingParameter]
    private JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Возвращает или задаёт текст поля.
    /// </summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик ввода.
    /// </summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик потери фокуса.
    /// </summary>
    [Parameter]
    public EventCallback OnBlur { get; set; }

    /// <summary>
    /// Возвращает или задаёт подпись поля.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Возвращает или задаёт подсказку пустого поля.
    /// </summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>
    /// Возвращает или задаёт CSS-классы поля.
    /// </summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// Возвращает или задаёт вид экранной клавиатуры.
    /// </summary>
    [Parameter]
    public InputMode InputMode { get; set; } = InputMode.text;

    /// <summary>
    /// Возвращает или задаёт наибольшую длину текста.
    /// </summary>
    [Parameter]
    public int MaxLength { get; set; } = DEFAULT_MAX_LENGTH;

    /// <summary>
    /// Возвращает или задаёт признак того, что ввод передаётся с каждым символом, а не по окончании.
    /// </summary>
    [Parameter]
    public bool Immediate { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что поле получает фокус при открытии.
    /// </summary>
    [Parameter]
    public bool AutoFocus { get; set; }

    /// <summary>
    /// Возвращает или задаёт текст ошибки либо <see langword="null"/>, если ошибки нет.
    /// </summary>
    [Parameter]
    public string? ErrorText { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusMaskedField"/>.
    /// </summary>
    public JanusMaskedField()
    {
    }

    // Точки стоят в поле вместо значения и вводом не считаются.
    private async Task OnValueChangedAsync(string? value)
    {
        if (value != JanusMask.MASK)
        {
            await ValueChanged.InvokeAsync(value);
        }
    }
}
