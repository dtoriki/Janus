using System.Globalization;
using Dtoriki.Blazor.Localization;
using Janus.Mud.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Janus.Mud.Components;

/// <summary>
/// Меню профиля: имя и почта пользователя, выбор темы и языка, действия приложения.
/// </summary>
/// <remarks>
/// Размещается внутри <see cref="JanusThemeProvider"/> и поставщика языка, как и переключатели, которые в нём лежат.
/// </remarks>
public partial class JanusProfileMenu : LocalizedComponentBase<JanusMudTexts>
{
    private const string ESCAPE_KEY = "Escape";

    private const string NO_INITIAL = "•";

    private bool _isOpen;

    private string Initial => Mask.IsHidden || string.IsNullOrWhiteSpace(Name)
        ? NO_INITIAL
        : StringInfo.GetNextTextElement(Name.Trim()).ToUpper(CultureInfo.CurrentCulture);

    /// <summary>
    /// Возвращает или задаёт действующую маску. Она скрывает имя и почту.
    /// </summary>
    [CascadingParameter]
    private JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Возвращает или задаёт имя пользователя. Его первая буква стоит на кнопке меню.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>
    /// Возвращает или задаёт адрес почты пользователя.
    /// </summary>
    [Parameter]
    public string? Email { get; set; }

    /// <summary>
    /// Возвращает или задаёт кнопки действий внизу меню.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusProfileMenu"/>.
    /// </summary>
    public JanusProfileMenu()
    {
    }

    private string? Protect(string? value)
    {
        return string.IsNullOrEmpty(value) ? value : Mask.Protect(value);
    }

    private void Toggle()
    {
        _isOpen = !_isOpen;
    }

    private void OnKeyDown(KeyboardEventArgs arguments)
    {
        if (arguments.Key == ESCAPE_KEY)
        {
            _isOpen = false;
        }
    }
}
