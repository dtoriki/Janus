using Dtoriki.Blazor.Localization;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud;

/// <summary>
/// Базовый класс компонентов бюджета: даёт словарь, маску чувствительных данных и вывод сумм с её учётом.
/// </summary>
/// <remarks>
/// Маска приходит каскадным параметром, и при её переключении компонент выводится заново. Без неё значения видны.
/// </remarks>
public abstract class BudgetComponentBase : LocalizedComponentBase<BudgetMudTexts>
{
    /// <summary>
    /// Возвращает или задаёт действующую маску.
    /// </summary>
    [CascadingParameter]
    protected JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Возвращает вывод сумм, который учитывает маску.
    /// </summary>
    protected MoneyText MoneyText => new(Mask);

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BudgetComponentBase"/>.
    /// </summary>
    protected BudgetComponentBase()
    {
    }
}
