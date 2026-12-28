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

    private static readonly string[] _nameKeys = [BudgetMudTexts.NAME_CARD, BudgetMudTexts.NAME_CASH, BudgetMudTexts.NAME_CREDIT_CARD];

    private string? _name;
    // Смысл суммы зависит от вида: у кредитного счёта это долг, у обычного — остаток.
    private decimal? _amount;
    private CreditAccountInput _credit = new();
    private AccountKindInput _kind = new OrdinaryAccountInput();
    private string? _failure;
    private bool _isAmountTouched;
    private bool _isChecked;
    private bool _isBusy;
    private bool _isCreated;

    private bool IsCredit => _kind == _credit;

    private decimal Balance => _kind.ConvertAmount(_amount) ?? 0;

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

        if (_isBusy || string.IsNullOrWhiteSpace(_name) || IsAmountInvalid || _kind.IsInvalid)
        {
            return;
        }

        _isBusy = true;

        try
        {
            _failure = await OnSave(_kind.CreateRequest(Balance, Today) with { Name = _name.Trim(), OpeningBalance = Balance });
        }
        finally
        {
            _isBusy = false;
        }

        _isCreated = _failure is null;
    }

    // Название «Кредитная карта» сразу открывает поля кредита.
    private void SelectName(string key)
    {
        _name = Localizer[key];
        SelectCredit(key == BudgetMudTexts.NAME_CREDIT_CARD);
    }

    // Введённая сумма остаётся прежней: её вводили, глядя на поле, а не на знак остатка.
    private void SelectCredit(bool isCredit)
    {
        _kind = isCredit ? _credit : new OrdinaryAccountInput();
    }

    private void Restart()
    {
        _name = null;
        _amount = null;
        _credit = new CreditAccountInput();
        _kind = new OrdinaryAccountInput();
        _isAmountTouched = false;
        _isChecked = false;
        _isCreated = false;
    }
}
