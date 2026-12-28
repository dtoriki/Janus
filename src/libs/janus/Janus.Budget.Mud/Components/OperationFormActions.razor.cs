using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Кнопки формы операции: сохранение, отмена и удаление, которое нужно подтвердить вторым нажатием.
/// </summary>
public partial class OperationFormActions : LocalizedComponentBase<BudgetMudTexts>
{
    private bool _isDeleteAsked;

    /// <summary>
    /// Возвращает или задаёт идентификатор формы, которую отправляет кнопка сохранения.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string FormId { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт действие отмены.
    /// </summary>
    [Parameter]
    public EventCallback OnCancel { get; set; }

    /// <summary>
    /// Возвращает или задаёт удаление. Если оно не задано, кнопки удаления нет.
    /// </summary>
    [Parameter]
    public Func<Task>? OnDelete { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationFormActions"/>.
    /// </summary>
    public OperationFormActions()
    {
    }

    // Первое нажатие только спрашивает: удалённую операцию не вернуть.
    private Task DeleteAsync()
    {
        if (!_isDeleteAsked)
        {
            _isDeleteAsked = true;

            return Task.CompletedTask;
        }

        return OnDelete!();
    }
}
