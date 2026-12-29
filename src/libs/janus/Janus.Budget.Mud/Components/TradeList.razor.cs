using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Сделки брокерского счёта. Длинный список открывается по частям.
/// </summary>
public partial class TradeList : BudgetComponentBase
{
    private const int FIRST_COUNT = 6;
    private const int PAGE_SIZE = 20;

    private int _addedCount;

    private int VisibleCount => FIRST_COUNT + _addedCount;

    /// <summary>
    /// Возвращает или задаёт сделки в том порядке, в котором их нужно показать.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TradeDetails> Trades { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на сделку.
    /// </summary>
    [Parameter]
    public EventCallback<TradeDetails> OnSelect { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="TradeList"/>.
    /// </summary>
    public TradeList()
    {
    }

    private string? GetProfit(TradeDetails trade)
    {
        return trade.Profit is null
            ? null
            : $" · {Localizer[trade.Profit < 0 ? BudgetMudTexts.TRADE_LOSS : BudgetMudTexts.PROFIT]} {MoneyText.FormatChange(trade.Profit.Value)}";
    }
}