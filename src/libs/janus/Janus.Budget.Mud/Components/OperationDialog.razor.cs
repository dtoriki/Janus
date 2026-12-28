using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Окно новой операции. Оно закрывается, только если данные сохранены.
/// </summary>
public partial class OperationDialog : LocalizedComponentBase<BudgetMudTexts>
{
    private readonly string _formId = $"operation-{Guid.NewGuid():N}";

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт данные и действия формы.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public OperationFormOptions Options { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationDialog"/>.
    /// </summary>
    public OperationDialog()
    {
    }
}
