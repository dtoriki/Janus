using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Окно счёта: название, сегодняшний остаток, банк, закрытие и удаление.
/// </summary>
/// <remarks>
/// Окно закрывается, только если данные сохранены. Причину отказа оно показывает под полями.
/// Новый сегодняшний остаток меняет остаток до первой операции, сами операции остаются прежними.
/// </remarks>
public partial class AccountDialog : LocalizedComponentBase<BudgetMudTexts>
{
    private readonly string _formId = $"account-{Guid.NewGuid():N}";

    private string? _name;
    private decimal? _balance;
    private Bank? _bank;
    private string? _digits;
    private string? _failure;
    private bool _isChecked;

    // Кнопки на время сохранения не отключаются: отключённая потеряла бы фокус, и Esc перестал бы закрывать окно.
    private bool _isBusy;
    private bool _isDeleteAsked;
    private bool _isCloseAsked;

    private bool IsDigitsInvalid => _bank is not null && !string.IsNullOrWhiteSpace(_digits) && !_digits.Trim().All(char.IsAsciiDigit);

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт счёт с остатком на сегодняшний день.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public AccountDetails Account { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сохранение счёта. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<SaveAccountRequest, Task<string?>> OnSave { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт удаление счёта. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<Task<string?>> OnDelete { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт закрытие счёта. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// Если закрытие не задано, его кнопки нет.
    /// </summary>
    [Parameter]
    public Func<Task<string?>>? OnClose { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AccountDialog"/>.
    /// </summary>
    public AccountDialog()
    {
    }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _name = Account.Name;
        _balance = Account.Balance;
        _bank = Account.Bank;
        _digits = Account.BankAccountDigits;
    }

    private async Task SaveAsync()
    {
        _isChecked = true;

        if (_isBusy || string.IsNullOrWhiteSpace(_name) || _balance is null || IsDigitsInvalid)
        {
            return;
        }

        SaveAccountRequest request = new()
        {
            Name = _name.Trim(),
            OpeningBalance = GetOpeningBalance(_balance.Value),
            Bank = _bank,
            BankAccountDigits = _bank is null || string.IsNullOrWhiteSpace(_digits) ? null : _digits.Trim(),
        };

        await CompleteAsync(() => OnSave(request));
    }

    private async Task DeleteAsync()
    {
        if (_isBusy)
        {
            return;
        }

        // Первое нажатие только спрашивает: удалённый счёт не вернуть.
        if (!_isDeleteAsked)
        {
            _isDeleteAsked = true;

            return;
        }

        await CompleteAsync(OnDelete);
    }

    private async Task CloseAsync()
    {
        if (_isBusy)
        {
            return;
        }

        // Первое нажатие объясняет, что будет со счётом.
        if (!_isCloseAsked)
        {
            _isCloseAsked = true;

            return;
        }

        await CompleteAsync(OnClose!);
    }

    private async Task CompleteAsync(Func<Task<string?>> action)
    {
        _isBusy = true;

        try
        {
            _failure = await action();
        }
        finally
        {
            _isBusy = false;
        }

        if (_failure is null)
        {
            Dialog.Close();
        }
    }

    private decimal GetOpeningBalance(decimal balance)
    {
        return Account.OpeningBalance + balance - Account.Balance;
    }

    private string GetBankName(Bank? bank)
    {
        return Localizer[bank is null ? BudgetMudTexts.BANK_NONE : BudgetMudTexts.ALFA_BANK];
    }

    private string? GetError(bool isInvalid, string key)
    {
        return _isChecked && isInvalid ? Localizer[key].Value : null;
    }
}
