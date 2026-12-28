using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Экран нового счёта с рисунком: круг оживает, когда счёт создан.
/// </summary>
public partial class NewAccountForm : LocalizedComponentBase<BudgetMudTexts>
{
    private sealed record FirstAccountDrawing(bool IsCreated);

    private static readonly string[] _nameKeys = [BudgetMudTexts.NAME_CARD, BudgetMudTexts.NAME_CASH, BudgetMudTexts.NAME_CREDIT_CARD, BudgetMudTexts.NAME_BROKERAGE];

    private string? _name;
    // Смысл суммы зависит от вида: остаток, долг или свободные деньги.
    private decimal? _amount;
    private AccountKindInputs _kinds = new();
    private string? _failure;
    private bool _isAmountTouched;
    private bool _isChecked;
    private bool _isBusy;
    private bool _isCreated;

    private decimal Balance => _kinds.Selected.ConvertAmount(_amount) ?? 0;

    private string? NameError => _isChecked && string.IsNullOrWhiteSpace(_name) ? Localizer[BudgetMudTexts.NAME_ERROR].Value : null;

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

        if (_isBusy || string.IsNullOrWhiteSpace(_name) || IsAmountInvalid || _kinds.Selected.IsInvalid)
        {
            return;
        }

        _isBusy = true;

        try
        {
            _failure = await OnSave(_kinds.Selected.CreateRequest(Balance, Today) with { Name = _name.Trim(), OpeningBalance = Balance });
        }
        finally
        {
            _isBusy = false;
        }

        _isCreated = _failure is null;
    }

    // Название подсказывает и вид счёта. Введённая сумма остаётся прежней: её вводили, глядя на поле, а не на знак остатка.
    private void SelectName(string key)
    {
        _name = Localizer[key];
        _kinds.Selected = key switch
        {
            BudgetMudTexts.NAME_CREDIT_CARD => _kinds.Credit,
            BudgetMudTexts.NAME_BROKERAGE => _kinds.Brokerage,
            _ => _kinds.All[0],
        };
    }

    private void Restart()
    {
        _name = null;
        _amount = null;
        _kinds = new AccountKindInputs();
        _isAmountTouched = false;
        _isChecked = false;
        _isCreated = false;
    }
}
