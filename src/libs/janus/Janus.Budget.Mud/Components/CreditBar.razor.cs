using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Полоса, которая показывает, какая часть кредитного лимита потрачена.
/// </summary>
public partial class CreditBar : ComponentBase
{
    private string Width => string.Create(CultureInfo.InvariantCulture, $"width:{Math.Clamp(-Balance / Limit, 0, 1) * 100:0.#}%");

    /// <summary>
    /// Возвращает или задаёт кредитный лимит. Он больше нуля.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public decimal Limit { get; set; }

    /// <summary>
    /// Возвращает или задаёт остаток счёта: долг отрицателен.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public decimal Balance { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CreditBar"/>.
    /// </summary>
    public CreditBar()
    {
    }
}
