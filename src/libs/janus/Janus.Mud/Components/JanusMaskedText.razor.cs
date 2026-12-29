using Dtoriki.Blazor.Localization;
using Janus.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Components;

/// <summary>
/// Выводит текст, в котором могут быть скрытые значения: на их месте стоит размытое слово «скрыто».
/// </summary>
/// <remarks>
/// Сам компонент ничего не скрывает: значения в тексте заранее заменяет <see cref="JanusMask.Protect"/>.
/// </remarks>
public partial class JanusMaskedText : LocalizedComponentBase<JanusMudTexts>
{
    /// <summary>
    /// Возвращает или задаёт действующую маску.
    /// </summary>
    [CascadingParameter]
    private JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Возвращает или задаёт текст. Скрытые значения в нём заменены на <see cref="JanusMask.MASK"/>.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string? Text { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusMaskedText"/>.
    /// </summary>
    public JanusMaskedText()
    {
    }
}
