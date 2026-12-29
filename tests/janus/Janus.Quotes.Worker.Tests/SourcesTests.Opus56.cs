/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы ExchangeClient, RatesClient и RoublePrice.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Виды бумаг: акции, фонды и облигации.
 * 2. Последняя цена, а без сделок — цена предыдущего дня. Время цены в московском часовом поясе.
 * 3. История цен по страницам.
 * 4. Курсы в кодировке windows-1251 с учётом номинала.
 * 5. Перевод цены биржи в рубли за одну бумагу.
 */

using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Quotes.Worker.Sources;
using Janus.Quotes.Worker.Updates;

namespace Janus.Quotes.Worker.Tests;

public partial class SourcesTests
{
    private static readonly ExchangeBoard _shares = new() { Market = "shares", Code = "TQBR" };
    private static readonly ExchangeBoard _bonds = new() { Market = "bonds", Code = "TQCB" };

    /*
     * Этот тест проверяет, что вид бумаги определяется по рынку и типу, а без краткого названия берётся код.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "\"1\"", "Share")]
    [InlineData(false, "\"2\"", "Share")]
    [InlineData(false, "\"J\"", "Fund")]
    [InlineData(false, "\"9\"", "Fund")]
    [InlineData(false, "null", "Share")]
    [InlineData(true, "\"J\"", "Bond")]
    public async Task GetSecuritiesAsync_ReturnsKind(bool isBond, string type, string expected)
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("securities.json", $$$"""{"securities":{"columns":["SECID","SHORTNAME","SECNAME","ISIN","SECTYPE"],"data":[["CODE",null,"","RU01",{{{type}}}]]}}"""));

        // Act
        ExchangeSecurity[] securities = await fixture.Exchange.GetSecuritiesAsync(isBond ? _bonds : _shares, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new ExchangeSecurity("CODE", Enum.Parse<SecurityKind>(expected), "CODE", "CODE", "RU01"), Assert.Single(securities));
    }

    /*
     * Этот тест проверяет выбор цены и её время: сделка до полуночи относится ко вчерашнему дню, а бумаги без цен пропущены.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("250.5", "\"18:30:00\"", "240", "\"2026-12-25\"", "250.5 2026-12-28T18:30+03:00")]
    [InlineData("250.5", "\"23:49:00\"", "240", "\"2026-12-25\"", "250.5 2026-12-27T23:49+03:00")]
    [InlineData("null", "\"18:30:00\"", "240", "\"2026-12-25\"", "240 2026-12-25T12:00+03:00")]
    [InlineData("null", "null", "null", "null", "")]
    [InlineData("0", "\"18:30:00\"", "0", "\"2026-12-25\"", "")]
    public async Task GetPricesAsync_ReturnsLastOrPreviousPrice(string last, string time, string previous, string previousDate, string expected)
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("securities.json", $$"""
            {
                "securities":{"columns":["SECID","SECTYPE","PREVPRICE","PREVDATE","FACEVALUE","FACEUNIT"],"data":[["CODE","1",{{previous}},{{previousDate}},3,"SUR"]]},
                "marketdata":{"columns":["SECID","LAST","TIME","SYSTIME"],"data":[["CODE",{{last}},{{time}},"2026-12-28 19:00:00"]]}
            }
            """));

        // Act
        ExchangePrice[] prices = await fixture.Exchange.GetPricesAsync(_shares, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', prices.Select(price =>
            string.Create(CultureInfo.InvariantCulture, $"{price.Price} {price.PricedAt:yyyy-MM-dd'T'HH:mmzzz}"))));
    }

    /*
     * Этот тест проверяет, что история читается, пока не придёт пустая страница, а дни без цены пропускаются.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task GetHistoryAsync_ReadsPages()
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("start=0", """
            {"history":{"columns":["BOARDID","TRADEDATE","CLOSE","LEGALCLOSEPRICE","ACCINT","FACEVALUE","FACEUNIT"],"data":[
                ["TQCB","2026-12-24",95.5,95.4,3.1,1000,"RUB"],
                ["TQCB","2026-12-25",null,96,3.2,1000,"RUB"],
                ["TQCB","2026-12-26",null,null,3.3,1000,"RUB"]]}}
            """));

        // Act
        ClosePrice[] prices = await fixture.Exchange.GetHistoryAsync(
            SecurityKind.Bond, "CODE", new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 26), TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            ("24 95.5, 25 96", 2),
            (string.Join(", ", prices.Select(price => string.Create(CultureInfo.InvariantCulture, $"{price.Date.Day} {price.Price}"))), fixture.Requests.Count));
    }

    /*
     * Этот тест проверяет цены дня: без сделок все равны расчётной цене, а расчётная цена за пределами дня их расширяет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("95,97,94,96,95.5", "95 97 94 96")]
    [InlineData("null,null,null,null,95.5", "95.5 95.5 95.5 95.5")]
    [InlineData("95,97,94,null,98", "95 98 94 98")]
    public async Task GetHistoryAsync_ReturnsDayPrices(string values, string expected)
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("start=0", $$$"""{"history":{"columns":["BOARDID","TRADEDATE","OPEN","HIGH","LOW","CLOSE","LEGALCLOSEPRICE"],"data":[["TQCB","2026-12-24",{{{values}}}]]}}"""));
        DateOnly day = new(2026, 12, 24);

        // Act
        ClosePrice[] prices = await fixture.Exchange.GetHistoryAsync(SecurityKind.Bond, "CODE", day, day, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(", ", prices.Select(price =>
            string.Create(CultureInfo.InvariantCulture, $"{price.Open} {price.High} {price.Low} {price.Price}"))));
    }

    /*
     * Этот тест проверяет, что открытие, максимум и минимум берутся только вместе с сегодняшней сделкой.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("250", "245 255 244")]
    [InlineData("null", "  ")]
    public async Task GetPricesAsync_ReturnsDayPrices(string last, string expected)
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("securities.json", $$"""
            {
                "securities":{"columns":["SECID","SECTYPE","PREVPRICE","PREVDATE","FACEVALUE","FACEUNIT"],"data":[["CODE","1",240,"2026-12-25",3,"SUR"]]},
                "marketdata":{"columns":["SECID","OPEN","HIGH","LOW","LAST","TIME","SYSTIME"],"data":[["CODE",245,255,244,{{last}},"18:30:00","2026-12-28 19:00:00"]]}
            }
            """));

        // Act
        ExchangePrice[] prices = await fixture.Exchange.GetPricesAsync(_shares, TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(", ", prices.Select(price => $"{price.Open} {price.High} {price.Low}")));
    }

    /*
     * Этот тест проверяет, что курс за 100 единиц делится на 100.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task GetLatestAsync_ReturnsUnitRates()
    {
        // Arrange
        using WorkerFixture fixture = new();
        fixture.Answers.Add(("XML_daily.asp", """<?xml version="1.0" encoding="windows-1251"?><ValCurs><Valute ID="R1"><CharCode>JPY</CharCode><Nominal>100</Nominal><Name>Иен</Name><Value>51,5</Value></Valute></ValCurs>"""));

        // Act
        CurrencyRate[] rates = await fixture.Rates.GetLatestAsync(TestContext.Current.CancellationToken)
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(new CurrencyRate("R1", "JPY", 0.515m), Assert.Single(rates));
    }

    /*
     * Этот тест проверяет перевод в рубли: цена облигации — процент от номинала, а курс нужен только облигациям с валютным номиналом.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Share", 250, 3, "USD", 250)]
    [InlineData("Fund", 12, 1, "SUR", 12)]
    [InlineData("Bond", 95, 1000, "SUR", 950)]
    [InlineData("Bond", 95, 400, "RUB", 380)]
    [InlineData("Bond", 95, 100, "USD", 7600)]
    public void Convert_ReturnsRoublesPerSecurity(string kindName, decimal price, decimal faceValue, string currency, decimal expected)
    {
        // Arrange
        SecurityKind kind = Enum.Parse<SecurityKind>(kindName);
        decimal rate = RoublePrice.NeedsRate(kind, currency) ? 80m : 1m;

        // Act
        decimal roubles = RoublePrice.Convert(kind, price, faceValue, rate);

        // Assert
        Assert.Equal(expected, roubles);
    }
}
