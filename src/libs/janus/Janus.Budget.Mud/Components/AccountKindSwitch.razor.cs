using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Переключатель вида счёта.
/// </summary>
public partial class AccountKindSwitch : LocalizedComponentBase<BudgetMudTexts>
{
    /// <summary>
    /// Возвращает или задаёт данные видов, из которых выбирает пользователь.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountKindInput> Kinds { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт данные выбранного вида.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public AccountKindInput Value { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт обработчик выбора вида.
    /// </summary>
    [Parameter]
    public EventCallback<AccountKindInput> ValueChanged { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountKindSwitch"/>.
    /// </summary>
    public AccountKindSwitch()
    {
    }
}