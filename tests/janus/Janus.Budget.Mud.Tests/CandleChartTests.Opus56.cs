/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются компоненты CandleChart и BrokerageViewSwitch и шкала TimelineScale.
 *
 * Тесты покрывают следующие аспекты:
 * 1. День, с которого графику нужны цены.
 * 2. Место, направление и подписи свечей.
 * 3. Объединение дней в недели.
 * 4. Шкала дешёвой бумаги.
 * 5. Пояснения, когда бумаг или цен нет.
 */

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Janus.Budget.Mud.Tests;

public partial class CandleChartTests
{
    private static readonly DateOnly _today = new(2026, 12, 28);

    /*
     * Этот тест проверяет первый день графика: это понедельник, до конца периода от него не меньше 90 дней и примерно не больше года.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("2026-12-01", "2026-09-28")]
    [InlineData("2026-07-01", "2026-06-29")]
    [InlineData("0001-01-01", "2025-12-22")]
    public void GetFirstDay_LimitsPeriod(string from, string expected)
    {
        // Arrange
        DateOnly first = Parse(from);

        // Act
        DateOnly day = CandleChart.GetFirstDay(first, _today);

        // Assert
        Assert.Equal(Parse(expected), day);
    }

    /*
     * Этот тест проверяет, что тени и тело свечи стоят по шкале от 100 до 120, а снизившаяся свеча отмечена.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(105, 115, "budget-candles__day 0+25 25+50 75+25")]
    [InlineData(115, 105, "budget-candles__day budget-candles__day--fall 0+25 25+50 75+25")]
    [InlineData(110, 110, "budget-candles__day 0+50 50+0 50+50")]
    public async Task CandleChart_PlacesCandle(int open, int close, string expected)
    {
        // Arrange
        SecurityCandle[] candles = [new(_today, open, 120m, 100m, close)];

        // Act
        string html = await RenderAsync(candles, SecurityKind.Share);

        // Assert
        Match candle = GetCandles().Match(html);
        Assert.Equal(expected, $"{candle.Groups[1].Value} {string.Join(' ', GetPlaces().Matches(candle.Value).Select(place => $"{place.Groups[1].Value}+{place.Groups[2].Value}"))}");
    }

    /*
     * Этот тест проверяет подписи: без указателя показаны цены последнего дня.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task CandleChart_ShowsLastDay()
    {
        // Arrange
        SecurityCandle[] candles = [new(_today.AddDays(-3), 1m, 2m, 1m, 2m), new(_today, 105.5m, 120m, 100m, 115m)];

        // Act
        string html = await RenderAsync(candles, SecurityKind.Share);

        // Assert
        Assert.Equal(
            "сегодня: Открытие 105,50 ₽, Максимум 120,00 ₽, Минимум 100,00 ₽, Закрытие 115,00 ₽",
            $"{GetDayName().Match(html).Groups[1].Value}: {string.Join(", ", GetPrices().Matches(html).Select(price => $"{price.Groups[1].Value} {price.Groups[2].Value}"))}");
    }

    /*
     * Этот тест проверяет, что до 130 дней показаны дневные свечи, а дальше — недельные.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(130, 130, "Одна свеча — один торговый день.")]
    [InlineData(133, 19, "Одна свеча — одна неделя.")]
    public async Task CandleChart_GroupsLongPeriod(int days, int expectedCount, string expectedNote)
    {
        // Arrange
        SecurityCandle[] candles = CreateDays(days);

        // Act
        string html = await RenderAsync(candles, SecurityKind.Share);

        // Assert
        Assert.Equal((expectedCount, true), (GetCandles().Count(html), html.Contains(expectedNote)));
    }

    /*
     * Этот тест проверяет цены недели: открытие первого дня, закрытие последнего, крайние цены — из всех дней.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task CandleChart_CombinesWeek()
    {
        // Arrange
        SecurityCandle[] candles = CreateDays(133);

        // Act
        string html = await RenderAsync(candles, SecurityKind.Share);

        // Assert
        Assert.Equal(
            "Неделя с 21 декабря: 1126,00 1142,00 1116,00 1133,00",
            $"{GetDayName().Match(html).Groups[1].Value}: {string.Join(' ', GetPrices().Matches(html).Select(price => price.Groups[2].Value.Replace(" ", "").Replace("₽", "")))}");
    }

    /*
     * Этот тест проверяет пояснения вместо графика. Пока цены загружаются, пояснения нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, true, "Цен этой бумаги за период пока нет.")]
    [InlineData(true, true, "")]
    [InlineData(false, false, "Свечи строятся по бумагам счёта")]
    public async Task CandleChart_ExplainsMissingData(bool isLoading, bool hasSecurity, string expected)
    {
        // Arrange
        SecurityCandle[]? candles = isLoading ? null : [];

        // Act
        string html = await RenderAsync(candles, hasSecurity ? SecurityKind.Share : null);

        // Assert
        Assert.StartsWith(expected, GetExplanation().Match(html).Groups[1].Value);
    }

    /*
     * Этот тест проверяет, что пояснение о купонном доходе есть только у облигаций.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Bond", true)]
    [InlineData("Share", false)]
    public async Task CandleChart_ExplainsBondPrices(string kind, bool expected)
    {
        // Arrange
        SecurityCandle[] candles = CreateDays(5);

        // Act
        string html = await RenderAsync(candles, Enum.Parse<SecurityKind>(kind));

        // Assert
        Assert.Equal(expected, html.Contains("без купонного дохода"));
    }

    /*
     * Этот тест проверяет шкалу цены: у дешёвой бумаги деления дробные, а при неизменной цене шкала не вырождается.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("2.11", "2.17", "2.1 2.15 2.2")]
    [InlineData("250", "290", "240 260 280 300")]
    [InlineData("100", "100", "99 100 101")]
    public void CreatePrecise_FitsSmallRange(string lowest, string highest, string expected)
    {
        // Arrange
        decimal min = decimal.Parse(lowest, CultureInfo.InvariantCulture);
        decimal max = decimal.Parse(highest, CultureInfo.InvariantCulture);

        // Act
        TimelineScale scale = TimelineScale.CreatePrecise(min, max);

        // Assert
        Assert.Equal(expected, string.Join(' ', scale.Ticks.Select(tick => tick.ToString("0.####", CultureInfo.InvariantCulture))));
    }

    /*
     * Этот тест проверяет переключатель: доступны стоимость и свечи, нажат выбранный график.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task BrokerageViewSwitch_ShowsViews()
    {
        // Arrange
        Dictionary<string, object?> parameters = new() { [nameof(BrokerageViewSwitch.Value)] = BrokerageView.Candles };

        // Act
        string html = await RenderAsync<BrokerageViewSwitch>(parameters);

        // Assert
        Assert.Equal("false Стоимость, true Свечи", string.Join(", ", GetButtons().Matches(html).Select(button => $"{button.Groups[1].Value} {button.Groups[2].Value}")));
    }

    [GeneratedRegex("<div class=\"(budget-candles__day(?: [^\"]*)?)\"[\\s\\S]*?</div>")]
    private static partial Regex GetCandles();

    [GeneratedRegex("top:([0-9.]+)%;height:([0-9.]+)%")]
    private static partial Regex GetPlaces();

    [GeneratedRegex("budget-candles__day-name\">([^<]*)<")]
    private static partial Regex GetDayName();

    [GeneratedRegex("<dt>([^<]*)</dt><dd>([^<]*)</dd>")]
    private static partial Regex GetPrices();

    [GeneratedRegex("budget-value__empty\">([^<]*)<")]
    private static partial Regex GetExplanation();

    [GeneratedRegex("aria-pressed=\"(true|false)\"[^>]*>([^<]*)<")]
    private static partial Regex GetButtons();

    // Дни идут подряд до воскресенья 27 декабря. Каждый следующий на рубль дороже, закрытие выше открытия на рубль.
    private static SecurityCandle[] CreateDays(int count)
    {
        return Enumerable.Range(0, count)
            .Select(index => new SecurityCandle(new DateOnly(2026, 12, 27).AddDays(index - count + 1), 1000m + index, 1010m + index, 990m + index, 1001m + index))
            .ToArray();
    }

    private static DateOnly Parse(string date)
    {
        return DateOnly.ParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static Task<string> RenderAsync(SecurityCandle[]? candles, SecurityKind? kind)
    {
        SecurityDetails security = new(Guid.NewGuid(), "CODE", "Пример", kind ?? SecurityKind.Share);
        SecurityDetails[] securities = kind is null ? [] : [security];

        return RenderAsync<CandleChart>(new Dictionary<string, object?>()
        {
            [nameof(CandleChart.Securities)] = securities,
            [nameof(CandleChart.SecurityId)] = security.Id,
            [nameof(CandleChart.Candles)] = candles,
            [nameof(CandleChart.Today)] = _today,
        });
    }

    private static async Task<string> RenderAsync<TComponent>(Dictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        await using ServiceProvider provider = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        await using HtmlRenderer renderer = new(provider, provider.GetRequiredService<ILoggerFactory>());
        string html = await renderer.Dispatcher.InvokeAsync(
            async () => (await renderer.RenderComponentAsync<TComponent>(ParameterView.FromDictionary(parameters))).ToHtmlString());

        return WebUtility.HtmlDecode(html).Replace('\u00a0', ' ').Replace('\u202f', ' ');
    }
}
