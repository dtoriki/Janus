using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Экран нового счёта с рисунком: круг оживает, когда счёт создан.
/// </summary>
public partial class NewAccountForm : BudgetComponentBase
{
    private sealed record FirstAccountDrawing(bool IsCreated);

    // null — пользователь не вводил название, и его подсказывает вид счёта.
    private string? _enteredName;
    // Смысл суммы зависит от вида: остаток, долг или свободные деньги.
    private decimal? _amount;
    private AccountKindInputs _kinds = new();
    private string? _failure;
    private bool _isAmountTouched;
    private bool _isChecked;
    private bool _isBusy;
    private bool _isCreated;

    private string Name => _enteredName ?? Localizer[_kinds.Selected.SuggestedName];

    private decimal Balance => _kinds.Selected.ConvertAmount(_amount) ?? 0;

    private string? NameError => _isChecked && string.IsNullOrWhiteSpace(Name) ? Localizer[BudgetMudTexts.NAME_ERROR].Value : null;

    // Нетронутое поле означает ноль, а введённый с ошибкой текст — нет.
    private bool IsAmountInvalid => _isAmountTouched && _amount is null;

    private string? AmountError => _isChecked && IsAmountInvalid ? Localizer[BudgetMudTexts.BALANCE_ERROR].Value : null;

    /// <summary>
    /// Возвращает или задаёт признак первого счёта: у пользователя ещё нет других.
    /// </summary>
    [Parameter]
    public bool IsFirst { get; set; }

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт сохранение счёта. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<SaveAccountRequest, Task<string?>> OnSave { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт обработчик ухода с экрана: после создания счёта или при отказе от него.
    /// </summary>
    [Parameter]
    public EventCallback OnComplete { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на кнопку загрузки выписки.
    /// </summary>
    [Parameter]
    public EventCallback OnImport { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="NewAccountForm"/>.
    /// </summary>
    public NewAccountForm()
    {
    }

    private async Task SaveAsync()
    {
        _isChecked = true;

        if (_isBusy || string.IsNullOrWhiteSpace(Name) || IsAmountInvalid || _kinds.Selected.IsInvalid)
        {
            return;
        }

        _isBusy = true;

        try
        {
            _failure = await OnSave(_kinds.Selected.CreateRequest(Balance, Today) with { Name = Name.Trim(), OpeningBalance = Balance });
        }
        finally
        {
            _isBusy = false;
        }

        _isCreated = _failure is null;
    }

    // Введённая сумма остаётся прежней: её вводили, глядя на поле, а не на знак остатка.
    private void SelectKind(AccountKindInput kind)
    {
        _kinds.Selected = kind;

        if (string.IsNullOrWhiteSpace(_enteredName))
        {
            _enteredName = null;
        }
    }

    private void Restart()
    {
        _enteredName = null;
        _amount = null;
        _kinds = new AccountKindInputs();
        _isAmountTouched = false;
        _isChecked = false;
        _isCreated = false;
    }
}
