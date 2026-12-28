using System.Globalization;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Цены одной бумаги в виде свечей. Свеча — это день, а если дней много — неделя.
/// </summary>
public partial class CandleChart : LocalizedComponentBase<BudgetMudTexts>
{
    private const int MIN_DAYS = 90;
    private const int MAX_DAYS = 366;
    private const int DAYS_IN_WEEK = 7;

    // Полгода торговых дней. Если их больше, дневные свечи на телефоне сливаются.
    private const int MAX_DAILY_CANDLES = 130;

    private const string TICK_FORMAT = "#,0.########";

    private SecurityCandle[] _shown = [];
    private TimelineScale? _scale;
    private bool _isWeekly;
    private SecurityCandle? _pointed;
    private IReadOnlyList<SecurityCandle>? _source;

    /// <summary>
    /// Возвращает или задаёт бумаги, из которых можно выбирать.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<SecurityDetails> Securities { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт идентификатор выбранной бумаги.
    /// </summary>
    [Parameter]
    public Guid SecurityId { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора бумаги.
    /// </summary>
    [Parameter]
    public EventCallback<Guid> SecurityIdChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт цены выбранной бумаги, упорядоченные по дням, либо <see langword="null"/>, пока они загружаются.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<SecurityCandle>? Candles { get; set; }

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="CandleChart"/>.
    /// </summary>
    public CandleChart()
    {
    }

    /// <summary>
    /// Возвращает день, с которого графику нужны цены. Это понедельник, а до конца периода от него не меньше 90 дней и примерно не больше года.
    /// </summary>
    /// <param name="from">Первый день периода.</param>
    /// <param name="to">Последний день периода.</param>
    /// <returns>Первый день графика.</returns>
    public static DateOnly GetFirstDay(DateOnly from, DateOnly to)
    {
        int days = Math.Clamp(to.DayNumber - from.DayNumber, MIN_DAYS, MAX_DAYS);

        return GetMonday(DateOnly.FromDayNumber(Math.Max(0, to.DayNumber - days)));
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (_source == Candles)
        {
            return;
        }

        _source = Candles;
        _isWeekly = Candles?.Count > MAX_DAILY_CANDLES;
        _shown = _isWeekly ? GroupByWeeks(Candles!) : Candles?.ToArray() ?? [];
        _scale = _shown.Length == 0 ? null : TimelineScale.CreatePrecise(_shown.Min(candle => candle.Low), _shown.Max(candle => candle.High));
        _pointed = _shown.FirstOrDefault(candle => candle.Date == _pointed?.Date);
    }

    private Task SelectAsync(ChangeEventArgs arguments)
    {
        return Guid.TryParse(arguments.Value as string, out Guid id) ? SecurityIdChanged.InvokeAsync(id) : Task.CompletedTask;
    }

    private string GetDayName(SecurityCandle candle)
    {
        return _isWeekly
            ? Localizer[BudgetMudTexts.CANDLE_WEEK, BudgetLabels.GetDate(Localizer, candle.Date, Today)]
            : BudgetLabels.GetDay(Localizer, candle.Date, Today);
    }

    private string GetTop(decimal price)
    {
        return Format(_scale!.GetOffset(price));
    }

    // Часть свечи между двумя ценами.
    private string GetPlace(decimal high, decimal low)
    {
        return $"top:{GetTop(high)};height:{Format(_scale!.GetOffset(low) - _scale.GetOffset(high))}";
    }

    private string GetClass(SecurityCandle candle)
    {
        string direction = candle.Close < candle.Open ? "budget-candles__day budget-candles__day--fall" : "budget-candles__day";

        return candle == _pointed ? $"{direction} budget-candles__day--pointed" : direction;
    }

    private static (string Key, decimal Price)[] GetPrices(SecurityCandle candle)
    {
        return
        [
            (BudgetMudTexts.CANDLE_OPEN, candle.Open),
            (BudgetMudTexts.CANDLE_HIGH, candle.High),
            (BudgetMudTexts.CANDLE_LOW, candle.Low),
            (BudgetMudTexts.CANDLE_CLOSE, candle.Close),
        ];
    }

    // Неделя открывается ценой первого торгового дня и закрывается ценой последнего.
    private static SecurityCandle[] GroupByWeeks(IReadOnlyList<SecurityCandle> days)
    {
        return days
            .GroupBy(day => GetMonday(day.Date))
            .Select(week => new SecurityCandle(week.Key, week.First().Open, week.Max(day => day.High), week.Min(day => day.Low), week.Last().Close))
            .ToArray();
    }

    // Первый день календаря — понедельник.
    private static DateOnly GetMonday(DateOnly date)
    {
        return DateOnly.FromDayNumber(date.DayNumber - (date.DayNumber % DAYS_IN_WEEK));
    }

    private static string Format(decimal share)
    {
        return (share * 100).ToString("0.###", CultureInfo.InvariantCulture) + "%";
    }
}
