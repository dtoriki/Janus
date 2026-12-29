using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Окно сделки с бумагой: покупка или продажа, бумага, количество, сумма, комиссия и день.
/// </summary>
/// <remarks>
/// Окно закрывается, только если данные сохранены. Причину отказа оно показывает под полями.
/// </remarks>
public partial class TradeDialog : BudgetComponentBase
{
    private static readonly (TradeKind Kind, string Key)[] _kinds =
    [
        (TradeKind.Buy, BudgetMudTexts.TRADE_BUY),
        (TradeKind.Sell, BudgetMudTexts.TRADE_SELL),
    ];

    private readonly string _formId = $"trade-{Guid.NewGuid():N}";

    private TradeKind _kind;
    private SecurityDetails? _security;
    private string? _quantityText;
    private decimal? _amount;
    private decimal? _fee = 0;
    private DateTime? _date;
    private bool _affectsMoney = true;
    private string? _failure;
    private bool _isChecked;

    // Кнопки на время сохранения не отключаются: отключённая потеряла бы фокус, и Esc перестал бы закрывать окно.
    private bool _isBusy;
    private bool _isDeleteAsked;

    // Поле хранит введённый текст, чтобы его могла скрыть маска.
    private int? Quantity => int.TryParse(_quantityText, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out int quantity) ? quantity : null;

    private bool IsQuantityInvalid => Quantity is null or < 1 or > BudgetLimits.TRADE_QUANTITY_MAX;

    // Стоимость введённого количества по последней известной цене.
    private decimal? AmountNow => IsQuantityInvalid || _security?.Price is null
        ? null
        : decimal.Round(_security.Price.Value * Quantity!.Value, BudgetLimits.AMOUNT_SCALE);

    // Сделку без денег сохранить можно: пополнение счёта могут внести позже неё.
    private decimal Shortage => TradeFunds.GetShortage(FreeMoney, Trade, _kind, _amount ?? 0, _fee ?? 0, _affectsMoney);

    [CascadingParameter]
    private IMudDialogInstance Dialog { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт счёт, на котором сделка.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Guid AccountId { get; set; }

    /// <summary>
    /// Возвращает или задаёт сделку либо <see langword="null"/> для новой.
    /// </summary>
    [Parameter]
    public TradeDetails? Trade { get; set; }

    /// <summary>
    /// Возвращает или задаёт бумагу, выбранную в новой сделке, либо <see langword="null"/>.
    /// </summary>
    [Parameter]
    public SecurityDetails? Security { get; set; }

    /// <summary>
    /// Возвращает или задаёт бумаги счёта. Они предлагаются, пока поле бумаги пустое.
    /// </summary>
    [Parameter]
    public IReadOnlyList<SecurityDetails> OwnSecurities { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт свободные деньги счёта. Если на сделку их не хватает, окно предупреждает об этом.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public decimal FreeMoney { get; set; }

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт поиск бумаг по названию, коду или ISIN.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<string, CancellationToken, Task<IReadOnlyList<SecurityDetails>>> OnSearch { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт сохранение сделки. Оно возвращает причину отказа либо <see langword="null"/> при успехе.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<SaveTradeRequest, Task<string?>> OnSave { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт удаление сделки. Без него кнопки удаления нет.
    /// </summary>
    [Parameter]
    public Func<Task<string?>>? OnDelete { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="TradeDialog"/>.
    /// </summary>
    public TradeDialog()
    {
    }

    /// <inheritdoc/>
    protected override void OnInitialized()
    {
        _kind = Trade?.Kind ?? TradeKind.Buy;
        _security = Trade?.Security ?? Security;
        _quantityText = Trade?.Quantity.ToString(CultureInfo.InvariantCulture);
        _amount = Trade?.Amount;
        _fee = Trade?.Fee ?? 0;
        _date = (Trade?.Date ?? Today).ToDateTime(TimeOnly.MinValue);
        _affectsMoney = Trade?.AffectsMoney ?? true;
    }

    // Пока поле не тронуто, в нём стоит название выбранной бумаги: искать по нему нечего.
    private async Task<IEnumerable<SecurityDetails>> FindSecuritiesAsync(string? text, CancellationToken cancellationToken)
    {
        return string.IsNullOrWhiteSpace(text) || text == _security?.Name
            ? OwnSecurities
            : await OnSearch(text.Trim(), cancellationToken);
    }

    private async Task SaveAsync()
    {
        _isChecked = true;

        if (_isBusy || _security is null || IsQuantityInvalid || _amount is null or <= 0 || _fee is null or < 0 || _date is null)
        {
            return;
        }

        SaveTradeRequest request = new()
        {
            AccountId = AccountId,
            SecurityId = _security.Id,
            Kind = _kind,
            Date = DateOnly.FromDateTime(_date.Value),
            Quantity = Quantity!.Value,
            Amount = _amount.Value,
            Fee = _fee.Value,
            AffectsMoney = _affectsMoney,
        };

        await CompleteAsync(() => OnSave(request));
    }

    private async Task DeleteAsync()
    {
        if (_isBusy)
        {
            return;
        }

        // Первое нажатие только спрашивает: удалённую сделку не вернуть.
        if (!_isDeleteAsked)
        {
            _isDeleteAsked = true;

            return;
        }

        await CompleteAsync(OnDelete!);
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

    private string? GetError(bool isInvalid, string key)
    {
        return _isChecked && isInvalid ? Localizer[key].Value : null;
    }
}