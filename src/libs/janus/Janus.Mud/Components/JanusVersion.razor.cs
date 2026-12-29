using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Components;

/// <summary>
/// Неяркая подпись с версией приложения в правом нижнем углу экрана.
/// </summary>
/// <remarks>
/// Подпись лежит поверх страницы и не мешает нажимать на то, что под ней.
/// Оформление содержит файл <c>_content/Janus.Mud/janus.css</c>.
/// </remarks>
public partial class JanusVersion : ComponentBase
{
    private Version? Number => Assembly?.GetName().Version;

    /// <summary>
    /// Возвращает или задаёт сборку приложения, версия которой выводится. Без неё подписи нет.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Assembly? Assembly { get; set; }
}
