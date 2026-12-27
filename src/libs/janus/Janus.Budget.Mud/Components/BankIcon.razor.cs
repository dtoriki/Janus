using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Значок Альфа-Банка.
/// </summary>
public partial class BankIcon : LocalizedComponentBase<BudgetMudTexts>
{
    private const int DEFAULT_SIZE = 20;

    /// <summary>
    /// Возвращает или задаёт сторону значка в пикселях.
    /// </summary>
    [Parameter]
    public int Size { get; set; } = DEFAULT_SIZE;

    /// <summary>
    /// Возвращает или задаёт признак украшения: банк уже назван рядом, и экранный диктор значок пропускает.
    /// </summary>
    [Parameter]
    public bool IsDecorative { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BankIcon"/>.
    /// </summary>
    public BankIcon()
    {
    }
}
