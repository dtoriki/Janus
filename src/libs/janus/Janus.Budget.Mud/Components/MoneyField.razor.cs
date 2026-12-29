using System.Globalization;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Крупное поле для суммы в рублях. Когда ввод закончен, сумма выводится с разделителями тысяч.
/// </summary>
public partial class MoneyField
{
    private string? _text;
    private decimal? _shownValue;
    private CultureInfo? _shownCulture;

    /// <summary>
    /// Возвращает или задаёт сумму. <see langword="null"/> — поле пустое или сумма введена с ошибкой.
    /// </summary>
    [Parameter]
    public decimal? Value { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик ввода суммы.
    /// </summary>
    [Parameter]
    public EventCallback<decimal?> ValueChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт подпись поля.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму, которую означает пустое поле. Об этом говорит подсказка в поле.
    /// <see langword="null"/> — сумму нужно ввести.
    /// </summary>
    [Parameter]
    public decimal? EmptyAmount { get; set; }

    /// <summary>
    /// Возвращает или задаёт подсказку пустого поля. <see langword="null"/> — подсказка о том, что введённое значение является суммой.
    /// </summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>
    /// Возвращает или задаёт текст ошибки либо <see langword="null"/>, если ошибки нет.
    /// </summary>
    [Parameter]
    public string? ErrorText { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что поле получает фокус при открытии.
    /// </summary>
    [Parameter]
    public bool AutoFocus { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="MoneyField"/>.
    /// </summary>
    public MoneyField()
    {
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        // Разделители прежнего языка на новом могут значить другое, поэтому введённая сумма выводится заново.
        bool isLanguageChanged = _shownCulture is not null && !_shownCulture.Equals(CultureInfo.CurrentCulture);
        _shownCulture = CultureInfo.CurrentCulture;

        // Свой же ввод возвращается сюда параметром, и текст под курсором менять нельзя.
        if (Value != _shownValue)
        {
            _shownValue = Value;
            _text = Value is null ? null : MoneyText.FormatInput(Value.Value);
        }
        else if (isLanguageChanged && Value is not null && !string.IsNullOrWhiteSpace(_text))
        {
            _text = MoneyText.FormatInput(Value.Value);
        }
    }

    // Подсказка — слова, а не число: число в пустом поле выглядит как введённая сумма. Маска её не скрывает: это не данные пользователя.
    private string GetPlaceholder()
    {
        if (Placeholder is not null)
        {
            return Placeholder;
        }

        return EmptyAmount is null
            ? Localizer[BudgetMudTexts.AMOUNT_PLACEHOLDER]
            : Localizer[BudgetMudTexts.AMOUNT_PLACEHOLDER_EMPTY, new MoneyText(JanusMask.Visible).Format(EmptyAmount.Value)];
    }

    private async Task OnTextChangedAsync(string? text)
    {
        ApplyCulture();
        _text = text;
        _shownValue = Read(text, EmptyAmount);

        await ValueChanged.InvokeAsync(_shownValue);
    }

    private void OnBlur()
    {
        if (_shownValue is not null)
        {
            ApplyCulture();
            _text = MoneyText.FormatInput(_shownValue.Value);
        }
    }

    internal static decimal? Read(string? text, decimal? emptyAmount)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return emptyAmount;
        }

        return MoneyText.TryParse(text, out decimal amount) ? amount : null;
    }
}
