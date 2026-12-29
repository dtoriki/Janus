using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Поля накопительного счёта: способ начисления процентов, ставка и, если она введена, сумма, до которой ставка действует.
/// </summary>
/// <remarks>
/// У созданного счёта способ начисления только показан: изменить его нельзя.
/// </remarks>
public partial class SavingsFields : BudgetComponentBase
{
    private readonly string _labelId = $"basis-{Guid.NewGuid():N}";

    private string? RateError => GetError(Input.IsRateInvalid, BudgetMudTexts.RATE_ERROR);

    private string? BaseRateError => GetError(Input.IsBaseRateInvalid, BudgetMudTexts.RATE_ERROR);

    /// <summary>
    /// Возвращает или задаёт введённые условия. Компонент изменяет этот же экземпляр.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public SavingsAccountInput Input { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт обработчик, который вызывается после изменения условий.
    /// </summary>
    [Parameter]
    public EventCallback InputChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что ошибки ввода пора показать.
    /// </summary>
    [Parameter]
    public bool IsChecked { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SavingsFields"/>.
    /// </summary>
    public SavingsFields()
    {
    }

    private Task NotifyAsync()
    {
        return InputChanged.InvokeAsync();
    }

    private Task SelectBasisAsync(InterestBasis basis)
    {
        Input.Basis = basis;

        return NotifyAsync();
    }

    private string? GetError(bool isInvalid, string key)
    {
        return IsChecked && isInvalid ? Localizer[key].Value : null;
    }
}
