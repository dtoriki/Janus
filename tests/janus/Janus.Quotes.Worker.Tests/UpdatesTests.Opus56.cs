/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы QuoteUpdater, SecurityDirectory, PriceHistoryUpdater, PriceHistory, QuoteUpdaterHealthCheck
 * и QuoteUpdateOptionsValidator.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Последние цены записываются в хранилище, облигация с валютным номиналом переводится в рубли.
 * 2. Сбой одного режима торгов не мешает остальным, но виден в проверке состояния.
 * 3. Справочник обновляется раз в час, запись о бумаге не заменяется новой.
 * 4. Цены закрытия загружаются с первой сделки по вчерашний день, без повторов, а у проданных бумаг — по последнюю сделку.
 * 5. Проверка настроек.
 */

using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Janus.Quotes.Worker.Updates;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Tests;

public partial class UpdatesTests
{
    private const string SHARES = """
        {
            "securities":{"columns":["SECID","SHORTNAME","SECNAME","ISIN","SECTYPE","PREVPRICE","PREVDATE","FACEVALUE","FACEUNIT"],
                "data":[["SHARE","Акция","Акция полная","RU01","1",240,"2025-12-30",3,"SUR"]]},
            "marketdata":{"columns":["SECID","OPEN","HIGH","LOW","LAST","TIME","SYSTIME"],"data":[["SHARE",245,255,244,250,"02:00:00","2026-01-01 03:00:00"]]}
        }
        """;

    private const string BONDS = """
        {
            "securities":{"columns":["SECID","SHORTNAME","SECNAME","ISIN","SECTYPE","PREVPRICE","PREVDATE","ACCRUEDINT","FACEVALUE","FACEUNIT"],
                "data":[["BOND","Облигация","Облигация полная","RU02","8",90,"2025-12-30",5,1000,"CNY"]]},
            "marketdata":{"columns":["SECID","OPEN","HIGH","LOW","LAST","TIME","SYSTIME"],"data":[["BOND",94,96,93,95,"02:00:00","2026-01-01 03:00:00"]]}
        }
        """;

    private const string RATES = """<?xml version="1.0" encoding="windows-1251"?><ValCurs><Valute ID="R01375"><CharCode>CNY</CharCode><Nominal>1</Nominal><Value>11,5</Value></Valute></ValCurs>""";

    /*
     * Этот тест проверяет цены в хранилище: у акции — как на бирже, у облигации — процент от номинала по курсу.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateAsync_SavesRoublePrices()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        using QuoteUpdater updater = fixture.CreateUpdater();
        DateTimeOffset pricedAt = new(2026, 1, 1, 2, 0, 0, TimeSpan.FromHours(3));

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            [new Quote("BOND", 10_925m, 5m, 10_350m, pricedAt, 10_810m, 11_040m, 10_695m), new Quote("SHARE", 250m, 0m, 240m, pricedAt, 245m, 255m, 244m)],
            fixture.Store.Quotes.Values.OrderBy(quote => quote.Code));
    }

    /*
     * Этот тест проверяет, что без курса валюты цена облигации не записывается: неверная хуже отсутствующей.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateAsync_SkipsBond_WithoutRate()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.RemoveAll(answer => answer.AddressPart == "XML_daily.asp");
        using QuoteUpdater updater = fixture.CreateUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["SHARE"], fixture.Store.Quotes.Keys);
    }

    /*
     * Этот тест проверяет, что при сбое одного режима цены другого записаны, а через пять минут проверка состояния не проходит.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(true, 6, "BOND,SHARE Healthy")]
    [InlineData(false, 6, "SHARE Unhealthy")]
    [InlineData(false, 3, "SHARE Healthy")]
    public async Task UpdateAsync_KeepsOtherBoards_IfOneFails(bool isBondBoardAvailable, int minutes, string expected)
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        if (!isBondBoardAvailable)
        {
            fixture.Answers.RemoveAll(answer => answer.AddressPart == "/TQCB/");
        }

        using QuoteUpdater updater = fixture.CreateUpdater();
        QuoteUpdaterHealthCheck check = new(updater, Options.Create(fixture.Options), fixture.Time);
        fixture.Time.Advance(TimeSpan.FromMinutes(minutes));

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        HealthCheckResult health = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);
        Assert.Equal(expected, $"{string.Join(',', fixture.Store.Quotes.Keys.Order())} {health.Status}");
    }

    /*
     * Этот тест проверяет, что справочник запрашивается раз в час, а цены — каждый раз.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(1, 1)]
    [InlineData(60, 2)]
    public async Task UpdateAsync_RefreshesDirectory_OncePerHour(int minutes, int expected)
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        using QuoteUpdater updater = fixture.CreateUpdater();
        await updater.UpdateAsync(TestContext.Current.CancellationToken);
        fixture.Time.Advance(TimeSpan.FromMinutes(minutes));

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, fixture.Requests.Count(request => request.Contains("/TQBR/") && !request.Contains("marketdata")));
    }

    /*
     * Этот тест проверяет, что известная бумага сохраняет запись и только получает новое название.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateAsync_KeepsKnownSecurity()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        Guid id = fixture.AddTrades("SHARE", SecurityKind.Share);
        using QuoteUpdater updater = fixture.CreateUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        SecurityEntity security = fixture.Execute(context => context.Securities.Single(security => security.Code == "SHARE"));
        Assert.Equal((id, "Акция"), (security.Id, security.Name));
    }

    /*
     * Этот тест проверяет, какие дни запрашиваются: за 366 дней до первой сделки и по вчера, а у полностью проданной бумаги — по последнюю сделку.
     * У бумаги, купленной сегодня, загружаются предыдущие цены.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("2025-12-20:10", "from=2024-12-19&till=2025-12-31")]
    [InlineData("2025-12-20:10 2025-12-25:-10", "from=2024-12-19&till=2025-12-25")]
    [InlineData("2025-12-20:10 2025-12-25:-4", "from=2024-12-19&till=2025-12-31")]
    [InlineData("2026-01-01:10", "from=2024-12-31&till=2025-12-31")]
    public async Task UpdateHistory_RequestsNeededDays(string trades, string expected)
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("/history/", WorkerFixture.EMPTY_HISTORY));
        fixture.AddTrades("SHARE", SecurityKind.Share, ParseTrades(trades));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', fixture.Requests.Select(GetPeriod)));
    }

    /*
     * Этот тест проверяет, что после загрузки запрашиваются только новые дни, а при более ранней сделке — только дни до загруженных.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateHistory_RequestsOnlyMissingDays()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("from=2024-12-19", CreateHistory(("TQBR", "2025-12-22", 100), ("TQBR", "2025-12-31", 110))));
        fixture.Answers.Add(("from=2024-12-09&till=2024-12-18", CreateHistory(("TQBR", "2024-12-16", 90))));
        fixture.Answers.Add(("from=2026-01-01", CreateHistory(("TQBR", "2026-01-01", 120))));
        fixture.AddTrades("SHARE", SecurityKind.Share, ParseTrades("2025-12-20:10"));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();
        await updater.UpdateAsync(cancellationToken);
        fixture.AddTrades("SHARE", SecurityKind.Share, ParseTrades("2025-12-10:1"));
        await updater.UpdateAsync(cancellationToken);
        fixture.Time.Advance(TimeSpan.FromDays(1));

        // Act
        await updater.UpdateAsync(cancellationToken);

        // Assert
        Assert.Equal("16=90 22=100 31=110 1=120", ReadPrices(fixture));
    }

    /*
     * Этот тест проверяет, что пока вчерашней цены нет, она запрашивается не чаще раза в час.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(1, 1)]
    [InlineData(60, 2)]
    public async Task UpdateHistory_WaitsForLateClose(int minutes, int expected)
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("/history/", WorkerFixture.EMPTY_HISTORY));
        fixture.AddTrades("SHARE", SecurityKind.Share, ParseTrades("2025-12-20:10"));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();
        await updater.UpdateAsync(TestContext.Current.CancellationToken);
        fixture.Time.Advance(TimeSpan.FromMinutes(minutes));

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, fixture.Requests.Count);
    }

    /*
     * Этот тест проверяет, что за день берётся одна цена — из первого по порядку режима, а чужие режимы пропускаются.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateHistory_TakesOneBoardPerDay()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("/history/", CreateHistory(
            ("SMAL", "2025-12-22", 1), ("TQTF", "2025-12-22", 2), ("TQBR", "2025-12-22", 3), ("SMAL", "2025-12-23", 4), ("TQTF", "2025-12-24", 5))));
        fixture.AddTrades("FUND", SecurityKind.Fund, ParseTrades("2025-12-20:10"));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("22=3 24=5", ReadPrices(fixture));
    }

    /*
     * Этот тест проверяет, что валютная облигация оценена по курсу своего дня, а в выходной действует курс последнего дня до него.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateHistory_UsesRateOfDay()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("/history/", """
            {"history":{"columns":["BOARDID","TRADEDATE","CLOSE","ACCINT","FACEVALUE","FACEUNIT"],"data":[
                ["TQCB","2025-12-22",100,5,1000,"CNY"],["TQCB","2025-12-28",100,6,1000,"CNY"]]}}
            """));
        fixture.Answers.Add(("XML_dynamic.asp", """
            <?xml version="1.0" encoding="windows-1251"?><ValCurs>
                <Record Date="20.12.2025" Id="R01375"><Nominal>1</Nominal><Value>11,0</Value></Record>
                <Record Date="27.12.2025" Id="R01375"><Nominal>1</Nominal><Value>12,0</Value></Record></ValCurs>
            """));
        fixture.AddTrades("BOND", SecurityKind.Bond, ParseTrades("2025-12-22:1"));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("22=11000 28=12000", ReadPrices(fixture));
    }

    /*
     * Этот тест проверяет, что открытие, максимум и минимум дня переведены в рубли так же, как закрытие.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateHistory_SavesDayPrices()
    {
        // Arrange
        using WorkerFixture fixture = CreateFixture();
        fixture.Answers.Add(("/history/", """
            {"history":{"columns":["BOARDID","TRADEDATE","OPEN","HIGH","LOW","CLOSE","FACEVALUE","FACEUNIT"],"data":[
                ["TQCB","2025-12-22",95,97,94,96,1000,"RUB"]]}}
            """));
        fixture.AddTrades("BOND", SecurityKind.Bond, ParseTrades("2025-12-22:1"));
        using PriceHistoryUpdater updater = fixture.CreateHistoryUpdater();

        // Act
        await updater.UpdateAsync(TestContext.Current.CancellationToken);

        // Assert
        SecurityPriceEntity day = fixture.Execute(context => context.SecurityPrices.Single());
        Assert.Equal((950m, 970m, 940m, 960m), (day.Open, day.High, day.Low, day.Price));
    }

    /*
     * Этот тест проверяет, что без адреса, режимов торгов или с нулевым промежутком приложение не запускается.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("", true)]
    [InlineData("interval", false)]
    [InlineData("address", false)]
    [InlineData("boards", false)]
    public void Validate_ChecksOptions(string broken, bool expected)
    {
        // Arrange
        using WorkerFixture fixture = new();
        QuoteUpdateOptions options = fixture.Options;
        options.Interval = broken == "interval" ? TimeSpan.Zero : options.Interval;
        options.RatesAddress = broken == "address" ? null : options.RatesAddress;
        options.Boards = broken == "boards" ? [] : options.Boards;

        // Act
        ValidateOptionsResult result = new QuoteUpdateOptionsValidator().Validate(null, options);

        // Assert
        Assert.Equal(expected, result.Succeeded);
    }

    private static WorkerFixture CreateFixture()
    {
        WorkerFixture fixture = new();
        fixture.Answers.AddRange([("/TQBR/", SHARES), ("/TQCB/", BONDS), ("XML_daily.asp", RATES)]);

        return fixture;
    }

    // Сделки записаны через пробел: день и количество, отрицательное у продажи.
    private static (string Date, int Quantity)[] ParseTrades(string trades)
    {
        return trades
            .Split(' ')
            .Select(trade => trade.Split(':'))
            .Select(parts => (parts[0], int.Parse(parts[1], CultureInfo.InvariantCulture)))
            .ToArray();
    }

    private static string CreateHistory(params (string Board, string Date, int Price)[] days)
    {
        string rows = string.Join(',', days.Select(day => $"[\"{day.Board}\",\"{day.Date}\",{day.Price},\"SUR\"]"));

        return $$$"""{"history":{"columns":["BOARDID","TRADEDATE","CLOSE","FACEUNIT"],"data":[{{{rows}}}]}}""";
    }

    private static string GetPeriod(string request)
    {
        return string.Join('&', request.Split('&').Where(part => part.StartsWith("from=") || part.StartsWith("till=")));
    }

    private static string ReadPrices(WorkerFixture fixture)
    {
        return fixture.Execute(context => string.Join(' ', context.SecurityPrices
            .OrderBy(price => price.Date)
            .AsEnumerable()
            .Select(price => string.Create(CultureInfo.InvariantCulture, $"{price.Date.Day}={price.Price:0.##}"))));
    }
}
