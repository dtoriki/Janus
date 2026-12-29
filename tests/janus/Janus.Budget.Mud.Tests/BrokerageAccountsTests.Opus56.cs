/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы брокерских счетов: AccountKindInputs, BrokerageAccountInput, TimelineScale, FlowLanes,
 * AccountTotals, MoneyText, подписи BudgetLabels и компоненты ValueChart, BrokerageSummary и AccountList.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Вид счёта в форме и запрос, который уходит на сервер.
 * 2. Стоимость брокерского счёта вместе с бумагами входит в общий остаток, а в списке у него своя группа.
 * 3. Подписи счёта, бумаги, сделки и времени цен на двух языках.
 * 4. Цена дешёвой бумаги и изменение в процентах, подписи итогов периода.
 * 5. Шкала и линия графика стоимости.
 * 6. Прибыль с комиссией и без неё.
 */

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;

namespace Janus.Budget.Mud.Tests;

public partial class BrokerageAccountsTests
{
    private static readonly DateOnly _today = new(2026, 12, 28);

    /*
     * Этот тест проверяет, какой вид выбран при открытии формы существующего счёта.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, typeof(OrdinaryAccountInput))]
    [InlineData("ordinary", typeof(OrdinaryAccountInput))]
    [InlineData("credit", typeof(CreditAccountInput))]
    [InlineData("brokerage", typeof(BrokerageAccountInput))]
    public void AccountKindInputs_SelectKindOfAccount(string? kind, Type expected)
    {
        // Arrange
        AccountDetails? account = kind switch
        {
            null => null,
            "credit" => new CreditAccountDetails(Guid.NewGuid(), "Кредитка", 0m, 0m) { Limit = 1000m },
            "brokerage" => CreateAccount(),
            _ => new AccountDetails(Guid.NewGuid(), "Карта", 0m, 0m),
        };

        // Act
        AccountKindInputs inputs = new(account);

        // Assert
        Assert.IsType(expected, inputs.Selected);
    }

    /*
     * Этот тест проверяет, что вид брокерского счёта доходит до сервера.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_KeepsKindInJson()
    {
        // Arrange
        BrokerageAccountInput input = new();

        // Act
        SaveAccountRequest request = input.CreateRequest(100m, _today) with { Name = "Брокерский" };

        // Assert
        Assert.Equal(AccountKinds.BROKERAGE, JsonSerializer.SerializeToElement(request).GetProperty(AccountKinds.DISCRIMINATOR).GetString());
    }

    /*
     * Этот тест проверяет, что деньги и бумаги брокерского счёта входят в сумму своих денег.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetOwn_IncludesBrokerageAccount()
    {
        // Arrange
        AccountDetails[] accounts = [new AccountDetails(Guid.NewGuid(), "Карта", 0m, 100m), CreateAccount()];

        // Act
        decimal own = AccountTotals.GetOwn(accounts);

        // Assert
        Assert.Equal(1600m, own);
    }

    /*
     * Этот тест проверяет, что брокерские счета стоят в списке отдельной группой со своей суммой.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task AccountList_SeparatesBrokerageAccounts()
    {
        // Arrange
        CreateLocalizer("ru");
        AccountDetails[] accounts = 
        [
            new CreditAccountDetails(Guid.NewGuid(), "Кредитка", 0m, 0m) { Limit = 1000m },
            CreateAccount(),
            new AccountDetails(Guid.NewGuid(), "Карта", 0m, 100m),
        ];

        // Act
        string html = await RenderAsync<AccountList>(new Dictionary<string, object?>()
        {
            [nameof(AccountList.Accounts)] = accounts,
            [nameof(AccountList.Today)] = _today,
        });

        // Assert
        Assert.Equal(
            "Обычные 100 ₽, Инвестиции 1 500 ₽, Кредитные 0 ₽",
            Normalize(string.Join(", ", GetGroups()
                .Matches(System.Net.WebUtility.HtmlDecode(html))
                .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"))));
    }

    /*
     * Этот тест проверяет сводку счёта: прибыль без комиссии показана, только если комиссия была.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(100, "Прибыль +100 ₽, Прибыль без комиссии +200 ₽")]
    [InlineData(0, "Прибыль +100 ₽")]
    public async Task BrokerageSummary_ShowsProfitWithAndWithoutFees(int fees, string expected)
    {
        // Arrange
        CreateLocalizer("ru");

        // Act
        string html = await RenderAsync<BrokerageSummary>(new Dictionary<string, object?>()
        {
            [nameof(BrokerageSummary.Account)] = CreateAccount() with { SecuritiesFees = fees },
            [nameof(BrokerageSummary.Today)] = _today,
        });

        // Assert
        Assert.Equal(expected, Normalize(string.Join(", ", GetSums()
            .Matches(System.Net.WebUtility.HtmlDecode(html))
            .Where(match => match.Groups[1].Value.StartsWith("Прибыль", StringComparison.Ordinal))
            .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"))));
    }

    /*
     * Этот тест проверяет строку списка счетов: группу, стоимость вместе с бумагами и подпись. Неизменившаяся цена в подпись не входит.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 25, "AccountsBrokerage | 1 500 ₽ | 1 500 ₽ | +25 ₽ за день · свободно 500 ₽")]
    [InlineData("ru", 0, "AccountsBrokerage | 1 500 ₽ | 1 500 ₽ | свободно 500 ₽")]
    [InlineData("en", -25, "AccountsBrokerage | 1,500 ₽ | 1,500 ₽ | −25 ₽ today · cash 500 ₽")]
    public void AccountLabels_ShowTotalValue(string language, int dayChange, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        BrokerageAccountDetails account = CreateAccount() with { DayChange = dayChange };

        // Act
        string text = string.Join(
            " | ",
            BudgetLabels.GetAccountGroup(account),
            BudgetLabels.GetBalance(localizer, JanusMask.Visible, account),
            BudgetLabels.GetGroupBalance(localizer, JanusMask.Visible, [account]),
            BudgetLabels.GetBrokerage(localizer, JanusMask.Visible, account));

        // Assert
        Assert.Equal(expected, Normalize(text));
    }

    /*
     * Этот тест проверяет подпись бумаги: без цены в ней только количество.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", "110.5", "110", 0, "10 шт. по 110,50 ₽ · +105 ₽ (+10,5 %) · +5 ₽ за день")]
    [InlineData("ru", "110", "110", 200, "10 шт. по 110,00 ₽ · +100 ₽ (+10 %) · без комиссии +300 ₽ (+37,5 %)")]
    [InlineData("ru", "90", "90", 0, "10 шт. по 90,00 ₽ · −100 ₽ (−10 %)")]
    [InlineData("en", "100", null, 0, "10 pcs at 100.00 ₽ · 0 ₽ (0 %)")]
    [InlineData("ru", null, null, 200, "10 шт.")]
    public void GetHolding_ReturnsNote(string language, string? price, string? previousPrice, int fees, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        SecurityDetails security = new(Guid.NewGuid(), "CODE", "Пример", SecurityKind.Share, ParseNumber(price));
        HoldingDetails holding = new(security, 10, 1000m, ParseNumber(previousPrice), fees);

        // Act
        string text = BudgetLabels.GetHolding(localizer, JanusMask.Visible, holding);

        // Assert
        Assert.Equal(expected, Normalize(text));
    }

    /*
     * Этот тест проверяет, что маска скрывает количество и прибыль, а биржевую цену и проценты оставляет.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetHolding_HidesQuantityAndProfit_WhenMasked()
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        SecurityDetails security = new(Guid.NewGuid(), "CODE", "Пример", SecurityKind.Share, 110m);
        HoldingDetails holding = new(security, 10, 1000m, 110m);

        // Act
        string text = BudgetLabels.GetHolding(localizer, JanusMask.Hidden, holding);

        // Assert
        Assert.Equal("•••• шт. по 110,00 ₽ · •••• (+10 %)", Normalize(text));
    }

    /*
     * Этот тест проверяет подпись сделки: комиссия и отметка о деньгах показаны, только если о них есть что сказать.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(0, true, "сегодня · 1 500 шт.")]
    [InlineData(5, true, "сегодня · 1 500 шт. · комиссия 5 ₽")]
    [InlineData(0, false, "сегодня · 1 500 шт. · без движения денег")]
    public void GetTrade_ReturnsNote(int fee, bool affectsMoney, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        SecurityDetails security = new(Guid.NewGuid(), "CODE", "Пример", SecurityKind.Share);
        TradeDetails trade = new(Guid.NewGuid(), TradeKind.Buy, _today, security, 1500, 100m, fee, affectsMoney);

        // Act
        string text = BudgetLabels.GetTrade(localizer, JanusMask.Visible, trade, _today);

        // Assert
        Assert.Equal(expected, Normalize(text));
    }

    /*
     * Этот тест проверяет время цен: у вчерашних цен назван и день.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(0, "18:45")]
    [InlineData(-1, "27 декабря, 18:45")]
    public void GetPriceTime_NamesPastDay(int day, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        DateTimeOffset pricedAt = new(_today.AddDays(day).ToDateTime(new TimeOnly(18, 45), DateTimeKind.Local));

        // Act
        string text = BudgetLabels.GetPriceTime(localizer, pricedAt, _today);

        // Assert
        Assert.Equal(expected, Normalize(text));
    }

    /*
     * Этот тест проверяет, что доли копейки у дешёвой бумаги не теряются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("1250.5", "1 250,50 ₽")]
    [InlineData("0.01235", "0,01235 ₽")]
    public void FormatPrice_KeepsSmallParts(string price, string expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru");

        // Act
        string text = MoneyText.FormatPrice(ParseNumber(price)!.Value);

        // Assert
        Assert.Equal(expected, Normalize(text));
    }

    /*
     * Этот тест проверяет линии денег брокерских счетов в «Потоке».
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", true, "С брокерских счетов 100")]
    [InlineData("ru", false, "На брокерские счета 1000")]
    [InlineData("en", false, "To brokerage accounts 1000")]
    public void CreateLanes_ReturnsBrokerageMoney(string language, bool isIncoming, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        AccountKindFlow[] flows = [new(AccountKinds.BROKERAGE, 100m, 1000m)];

        // Act
        FlowLane lane = Assert.Single(FlowLanes.Create(flows, isIncoming));

        // Assert
        Assert.Equal(expected, string.Create(CultureInfo.InvariantCulture, $"{BudgetLabels.GetAccountKind(localizer, lane.AccountKind!, isIncoming)} {lane.Amount:0}"));
    }

    /*
     * Этот тест проверяет изменение общего остатка в «Потоке»: часть, которую дали бумаги, названа отдельно, а перевод на брокерский счёт его не меняет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(1150, "из них бумаги +100 ₽")]
    [InlineData(1050, "")]
    public async Task MoneyFlow_NamesSecuritiesChange(int closingBalance, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        FlowReport report = new(
            [new CategoryTotal(null, 50m)], [], [], [], [], [], [new AccountKindFlow(AccountKinds.BROKERAGE, 0m, 300m, IsOwnMoney: true)], closingBalance, _today, 1000m);

        // Act
        string html = await RenderAsync<MoneyFlow>(new Dictionary<string, object?>()
        {
            [nameof(MoneyFlow.Report)] = report,
            [nameof(MoneyFlow.Period)] = BudgetPeriod.CurrentMonth,
            [nameof(MoneyFlow.Today)] = _today,
        });

        // Assert
        Assert.Equal(expected, Normalize(GetSecuritiesChange().Match(System.Net.WebUtility.HtmlDecode(html)).Value));
    }

    /*
     * Этот тест проверяет прибыль и убыток от продажи в «Потоке»: они входят в «Пришло» и «Ушло» и названы при любой группировке,
     * а часть изменения от бумаг включает их целиком.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(FlowGrouping.Category)]
    [InlineData(FlowGrouping.Mcc)]
    [InlineData(FlowGrouping.Title)]
    public async Task MoneyFlow_CountsSales(FlowGrouping grouping)
    {
        // Arrange
        CreateLocalizer("ru");
        FlowReport report = new([], [], [], [], [], [], [], 1005m, _today, 1000m, SaleProfit: 30m, SaleLoss: 10m);

        // Act
        string html = await RenderAsync<MoneyFlow>(new Dictionary<string, object?>()
        {
            [nameof(MoneyFlow.Report)] = report,
            [nameof(MoneyFlow.Grouping)] = grouping,
            [nameof(MoneyFlow.Period)] = BudgetPeriod.CurrentMonth,
            [nameof(MoneyFlow.Today)] = _today,
        });

        // Assert
        string text = Normalize(System.Net.WebUtility.HtmlDecode(html));
        Assert.Equal(
            (true, true, true, true, "из них бумаги +5 ₽"),
            (text.Contains("Пришло<strong>30 ₽", StringComparison.Ordinal),
                text.Contains("Ушло<strong>10 ₽", StringComparison.Ordinal),
                text.Contains(">Прибыль от продажи бумаг</span><b>30 ₽", StringComparison.Ordinal),
                text.Contains(">Убыток от продажи бумаг</span><b>10 ₽", StringComparison.Ordinal),
                Normalize(GetSecuritiesChange().Match(System.Net.WebUtility.HtmlDecode(html)).Value)));
    }

    /*
     * Этот тест проверяет итоги счёта за всё время и напоминание о сделках, которых не хватает.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 0, "Внесено 1 000 ₽, Выведено 300 ₽, Заработано +130 ₽", false)]
    [InlineData("ru", 500, "Внесено 1 000 ₽, Выведено 300 ₽, Заработано +130 ₽", true)]
    [InlineData("en", 0, "Deposited 1,000 ₽, Withdrawn 300 ₽, Earned +130 ₽", false)]
    public async Task BrokerageSummary_ShowsLifetimeTotals(string language, int unknownTrades, string expected, bool isReminded)
    {
        // Arrange
        CreateLocalizer(language);
        BrokerageAccountDetails account = new(Guid.NewGuid(), "Брокер", 0m, 830m)
        {
            Deposited = 1000m,
            Withdrawn = 300m,
            Earned = 130m,
            UnknownTrades = unknownTrades,
        };

        // Act
        string html = await RenderAsync<BrokerageSummary>(new Dictionary<string, object?>()
        {
            [nameof(BrokerageSummary.Account)] = account,
            [nameof(BrokerageSummary.Today)] = _today,
        });

        // Assert
        Assert.Equal((expected, isReminded), (
            Normalize(string.Join(", ", GetSums()
                .Matches(System.Net.WebUtility.HtmlDecode(html))
                .Skip(2)
                .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"))),
            GetPrices().IsMatch(html)));
    }

    /*
     * Этот тест проверяет, что прибыль продажи входит в доходы периода, а в сделках остаётся только возвращённая стоимость бумаг.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task AccountSummary_CountsSaleProfitAsIncome()
    {
        // Arrange
        CreateLocalizer("ru");
        AccountReport report = new(0m, 130m, [], [], [], [], [], [], 0m, 0m, null, SaleProfit: 30m);

        // Act
        string html = await RenderAsync<AccountSummary>(new Dictionary<string, object?>()
        {
            [nameof(AccountSummary.Report)] = report,
            [nameof(AccountSummary.HasSecurities)] = true,
            [nameof(AccountSummary.Today)] = _today,
        });

        // Assert
        Assert.Equal(
            "Свободно в начале 0 ₽, Пришло +30 ₽, Ушло 0 ₽, Сделки с бумагами +100 ₽, Свободно в конце 130 ₽",
            Normalize(string.Join(", ", GetSums()
                .Matches(System.Net.WebUtility.HtmlDecode(html))
                .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"))));
    }

    /*
     * Этот тест проверяет, что в списке сделок у продажи указана прибыль или убыток, а у покупки — нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(30, " · Прибыль +30 ₽")]
    [InlineData(-30, " · Убыток −30 ₽")]
    [InlineData(null, "")]
    public async Task TradeList_ShowsProfit(int? profit, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        SecurityDetails security = new(Guid.NewGuid(), "SHARE", "Акция", SecurityKind.Share, null, null);
        TradeDetails trade = new(Guid.NewGuid(), TradeKind.Sell, _today, security, 1, 130m, 0m, true, profit);

        // Act
        string html = await RenderAsync<TradeList>(new Dictionary<string, object?>()
        {
            [nameof(TradeList.Trades)] = new[] { trade },
            [nameof(TradeList.Today)] = _today,
        });

        // Assert
        Assert.Equal(expected, Normalize(GetProfit().Match(System.Net.WebUtility.HtmlDecode(html)).Value));
    }

    /*
     * Этот тест проверяет, что шкала стоимости начинается у наименьшего значения, а не с нуля, и не ломается без изменений.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(980000, 1010000, "980000;1000000;1020000")]
    [InlineData(100, 100, "0;500;1000")]
    [InlineData(5000, 5000, "5000;5500;6000")]
    public void CreateScale_StartsNearLowestValue(int lowest, int highest, string expected)
    {
        // Arrange
        AccountValue[] values = [new(_today, lowest, 0m), new(_today.AddDays(1), 0m, highest)];

        // Act
        TimelineScale scale = TimelineScale.Create(values);

        // Assert
        Assert.Equal(expected, string.Join(';', scale.Ticks.Select(tick => tick.ToString("0.##", CultureInfo.InvariantCulture))));
    }

    /*
     * Этот тест проверяет линию графика: место точки зависит от даты, а не от номера, и записано с точкой при любом языке.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("0:1000 1:1500 8:2000", "0,100 12.5,50 100,0")]
    [InlineData("0:1000", "")]
    [InlineData("", "")]
    public async Task ValueChart_DrawsLineByDates(string days, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        AccountValue[] values = days
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(day => day.Split(':').Select(int.Parse).ToArray())
            .Select(day => new AccountValue(_today.AddDays(day[0] - 8), day[1], 0m))
            .ToArray();

        // Act
        string html = await RenderAsync<ValueChart>(new Dictionary<string, object?>()
        {
            [nameof(ValueChart.Values)] = values,
            [nameof(ValueChart.Today)] = _today,
        });

        // Assert
        Assert.Equal(expected, GetPoints().Match(html).Groups[1].Value);
    }

    /*
     * Этот тест проверяет пояснение о ценах: время цен, отсутствие цен или ничего, если бумаг нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, 900, "Цены Московской биржи")]
    [InlineData(false, 900, "Цен пока нет")]
    [InlineData(false, 0, "")]
    public async Task BrokerageSummary_ExplainsPrices(bool hasPrices, int cost, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        BrokerageAccountDetails account = CreateAccount() with { SecuritiesCost = cost, PricedAt = hasPrices ? DateTimeOffset.UtcNow : null };

        // Act
        string html = await RenderAsync<BrokerageSummary>(new Dictionary<string, object?>()
        {
            [nameof(BrokerageSummary.Account)] = account,
            [nameof(BrokerageSummary.Today)] = _today,
        });

        // Assert
        Assert.StartsWith(expected, System.Net.WebUtility.HtmlDecode(GetPrices().Match(html).Groups[1].Value));
    }

    /*
     * Этот тест проверяет итоги периода: у счёта с бумагами остатки названы свободными деньгами, а изменение от сделок показано отдельно.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, "Свободно в начале 100 ₽, Пришло +50 ₽, Ушло 0 ₽, Сделки с бумагами −120 ₽, Свободно в конце 30 ₽")]
    [InlineData(false, "Было в начале 100 ₽, Пришло +50 ₽, Ушло 0 ₽, Сделки с бумагами −120 ₽, Стало в конце 30 ₽")]
    public async Task AccountSummary_NamesFreeMoney(bool hasSecurities, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        AccountReport report = new(100m, 30m, [new CategoryTotal(null, 50m)], [], [], [], [], [], 0m, 0m, null);

        // Act
        string html = await RenderAsync<AccountSummary>(new Dictionary<string, object?>()
        {
            [nameof(AccountSummary.Report)] = report,
            [nameof(AccountSummary.HasSecurities)] = hasSecurities,
            [nameof(AccountSummary.Today)] = _today,
        });

        // Assert
        Assert.Equal(expected, Normalize(string.Join(", ", GetSums()
            .Matches(System.Net.WebUtility.HtmlDecode(html))
            .Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}"))));
    }

    [GeneratedRegex("<dt>([^<]*)</dt>\\s*<dd>([^<]*)</dd>")]
    private static partial Regex GetSums();

    [GeneratedRegex("budget-group\"><span>([^<]*)</span><span>([^<]*)</span>")]
    private static partial Regex GetGroups();

    [GeneratedRegex("из них бумаги [^<]*")]
    private static partial Regex GetSecuritiesChange();

    [GeneratedRegex(" · (Прибыль|Убыток)[^<]*")]
    private static partial Regex GetProfit();

    [GeneratedRegex("points=\"([^\"]*)\"")]
    private static partial Regex GetPoints();

    [GeneratedRegex("budget-summary__prices\">([^<]*)<")]
    private static partial Regex GetPrices();

    private static BrokerageAccountDetails CreateAccount()
    {
        return new BrokerageAccountDetails(Guid.NewGuid(), "Брокерский", 0m, 500m) { SecuritiesValue = 1000m, SecuritiesCost = 900m };
    }

    private static decimal? ParseNumber(string? text)
    {
        return text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
    }

    private static string Normalize(string text)
    {
        return text.Replace('\u00a0', ' ').Replace('\u202f', ' ');
    }

    private static async Task<string> RenderAsync<TComponent>(Dictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        await using ServiceProvider provider = CreateServices();
        await using HtmlRenderer renderer = new(provider, provider.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TComponent>(ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    private static IStringLocalizer CreateLocalizer(string language)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;

        return CreateServices().GetRequiredService<IStringLocalizer<BudgetMudTexts>>();
    }

    private static ServiceProvider CreateServices()
    {
        return new ServiceCollection().AddLogging().AddLocalization().AddSingleton(Mock.Of<IJSRuntime>()).BuildServiceProvider();
    }
}
