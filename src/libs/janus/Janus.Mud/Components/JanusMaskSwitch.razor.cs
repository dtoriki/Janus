using Dtoriki.Blazor.Localization;
using Janus.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Components;

/// <summary>
/// Кнопка, которая скрывает и показывает чувствительные данные.
/// </summary>
/// <remarks>
/// Работает внутри <see cref="JanusMaskProvider"/>; без него нажатие ничего не меняет.
/// </remarks>
public partial class JanusMaskSwitch : LocalizedComponentBase<JanusMudTexts>
{
    private string Label => Localizer[Mask.IsHidden ? JanusMudTexts.MASK_SHOW : JanusMudTexts.MASK_HIDE];

    /// <summary>
    /// Возвращает или задаёт поставщик маски, в котором размещена кнопка.
    /// </summary>
    [CascadingParameter]
    private JanusMaskProvider? Provider { get; set; }

    /// <summary>
    /// Возвращает или задаёт действующую маску.
    /// </summary>
    [CascadingParameter]
    private JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusMaskSwitch"/>.
    /// </summary>
    public JanusMaskSwitch()
    {
    }

    private async Task ToggleAsync()
    {
        if (Provider is not null)
        {
            await Provider.ToggleAsync();
        }
    }
}
