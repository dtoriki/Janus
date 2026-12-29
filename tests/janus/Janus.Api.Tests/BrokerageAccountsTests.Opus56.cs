/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются брокерские счета API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Свободные деньги меняют и операции, и сделки, если сделка не отмечена как сделанная раньше.
 * 2. Количество и потраченное на бумаги считаются по средней цене вместе с комиссией.
 * 3. Цена берётся из хранилища, а если его нет — из последней цены закрытия.
 * 4. Стоимость по дням: цена закрытия действует до следующей, без цены бумага стоит столько, сколько заплачено.
 * 5. Счёт не входит в общий остаток, переводы на него показаны в «Потоке» отдельно.
 * 6. Продать больше, чем есть, нельзя ни одним из изменений.
 * 7. Счёт со сделками нельзя удалить и сделать другим, а с бумагами — закрыть.
 * 8. Поиск бумаг и доступ только к своим сделкам.
 */

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class BrokerageAccountsTests
{
    private const string TODAY = "2026-12-20";

    private static readonly Guid _shareId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid _bondId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid _fundId = Guid.Parse("00000000-0000-0000-0000-000000000003");
    private static readonly DateTimeOffset _pricedAt = new(2026, 12, 20, 15, 0, 0, TimeSpan.FromHours(3));

    /*
     * Этот тест проверяет, что покупка уменьшает свободные деньги на сумму с комиссией, продажа увеличивает на сумму без неё,
     * а сделка с отметкой «*» денег не меняет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", 1000)]
    [InlineData("12-01:10:500:5", 495)]
    [InlineData("12-01:10:500:5 12-02:-4:300:3", 792)]
    [InlineData("12-01:10:500:5:*", 1000)]
    [InlineData("12-01:10:500:5:* 12-02:-4:300:3", 1297)]
    public async Task GetAccounts_ReturnsFreeMoney(string trades, decimal expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 1000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);

        // Act
        BrokerageAccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(expected, account.Balance);
    }

    /*
     * Этот тест проверяет количество и потраченное: комиссия покупки входит в него, а продажа уменьшает его
     * пропорционально. Полностью проданной бумаги в списке нет. Порядок ввода сделок не важен.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-01:10:1000:10", "10 1010.00")]
    [InlineData("12-01:10:1000:0 12-02:10:2000:0", "20 3000.00")]
    [InlineData("12-01:10:1000:0 12-02:10:2000:0 12-03:-5:1:0", "15 2250.00")]
    [InlineData("12-01:3:100:0 12-02:-1:50:0", "2 66.67")]
    [InlineData("12-01:10:1000:0 12-02:-10:1200:0", "")]
    [InlineData("12-01:10:1000:0 12-02:-10:1200:0 12-03:1:90:0", "1 90.00")]
    [InlineData("12-02:10:2000:0 12-01:10:1000:0 12-02:-10:1:0", "10 1500.00")]
    public async Task GetHoldings_ReturnsQuantityAndCost(string trades, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);

        // Act
        HoldingDetails[] holdings = await api.GetAsync<HoldingDetails[]>($"/api/accounts/{id}/holdings?on={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', holdings.Select(holding => Format($"{holding.Quantity} {holding.Cost:F2}"))));
    }

    /*
     * Этот тест проверяет стоимость, прибыль и изменение за день. Цена облигации включает накопленный купонный доход.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetHoldings_UsesLatestQuote()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _bondId, "12-01:10:9000:0", cancellationToken);
        await api.Quotes.SaveAsync([new Quote("BOND", 950m, 12.5m, 940m, _pricedAt)], cancellationToken);

        // Act
        HoldingDetails holding = Assert.Single(await api.GetAsync<HoldingDetails[]>($"/api/accounts/{id}/holdings?on={TODAY}", cancellationToken));

        // Assert
        Assert.Equal((9625m, 625m, 100m), (holding.Value, holding.Profit, holding.DayChange));
    }

    /*
     * Этот тест проверяет, что без последней цены берётся последняя цена закрытия, а без неё бумага стоит столько, сколько заплачено.
     * Недоступное хранилище не мешает ответу.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(true, "", 500)]
    [InlineData(true, "12-01:60 12-10:70", 700)]
    [InlineData(false, "12-01:60 12-10:70", 700)]
    public async Task GetAccounts_FallsBackToClosePrice(bool isStoreAvailable, string closes, decimal expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:500:0", cancellationToken);
        await AddClosesAsync(api, _shareId, closes, cancellationToken);
        api.Quotes.IsAvailable = isStoreAvailable;

        // Act
        BrokerageAccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(expected, account.SecuritiesValue);
    }

    /*
     * Этот тест проверяет, что без последней цены у каждой бумаги берётся её собственная последняя цена закрытия,
     * а бумага с последней ценой оценена по ней.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false, 1000)]
    [InlineData(true, 1200)]
    public async Task GetAccounts_UsesLastCloseOfEachSecurity(bool hasQuote, decimal expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:500:0:*", cancellationToken);
        await AddTradesAsync(api, id, _fundId, "12-01:100:200:0:*", cancellationToken);
        await AddClosesAsync(api, _shareId, "12-02:60 12-10:70", cancellationToken);
        await AddClosesAsync(api, _fundId, "12-03:2 12-08:3", cancellationToken);
        Quote[] quotes = hasQuote ? [new Quote("SHARE", 90m, 0m, 70m, _pricedAt)] : [];
        await api.Quotes.SaveAsync(quotes, cancellationToken);

        // Act
        BrokerageAccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(expected, account.SecuritiesValue);
    }

    /*
     * Этот тест проверяет сводку счёта: стоимость и потраченное складываются по всем бумагам.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAccounts_ReturnsBrokerageSummary()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 10_000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:500:0", cancellationToken);
        await AddTradesAsync(api, id, _fundId, "12-01:100:200:0", cancellationToken);
        await api.Quotes.SaveAsync(
            [new Quote("SHARE", 60m, 0m, 55m, _pricedAt.AddHours(-1)), new Quote("FUND", 2.1m, 0m, 2m, _pricedAt)],
            cancellationToken);

        // Act
        BrokerageAccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(
            (9300m, 810m, 700m, 60m, (DateTimeOffset?)_pricedAt, 10_110m),
            (account.Balance, account.SecuritiesValue, account.SecuritiesCost, account.DayChange, account.PricedAt, account.TotalValue));
    }

    /*
     * Этот тест проверяет стоимость по дням. До первой цены бумага стоит столько, сколько заплачено, цена закрытия действует до следующей,
     * а сегодняшний день оценён по последней цене. Дней до первой сделки в ответе нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("2026-12-01", "12-15:500+500 12-16:500+500 12-17:500+600 12-18:500+600 12-19:700+320 12-20:700+360")]
    [InlineData("0001-01-01", "12-15:500+500 12-16:500+500 12-17:500+600 12-18:500+600 12-19:700+320 12-20:700+360")]
    [InlineData("2026-12-18", "12-18:500+600 12-19:700+320 12-20:700+360")]
    public async Task GetValues_ReturnsMoneyAndSecuritiesByDay(string from, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 1000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-15:10:500:0 12-19:-5:200:0", cancellationToken);
        await AddClosesAsync(api, _shareId, "12-17:60 12-19:64", cancellationToken);
        await api.Quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 64m, _pricedAt)], cancellationToken);

        // Act
        AccountValue[] values = await api.GetAsync<AccountValue[]>($"/api/accounts/{id}/values?from={from}&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', values.Select(value => Format($"{value.Date:MM-dd}:{value.Money:0.##}+{value.Securities:0.##}"))));
    }

    /*
     * Этот тест проверяет цены нескольких бумаг: у каждой в начале периода действует её собственная последняя цена до него,
     * цена первого дня периода её заменяет, а бумага без цен до периода стоит столько, сколько заплачено. Цены после периода не нужны.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-02:60 12-05:70 12-09:80", "12-03:3", "12-10:1100 12-11:1100")]
    [InlineData("12-02:60 12-10:90", "12-03:3 12-08:4", "12-10:1300 12-11:1300")]
    [InlineData("12-09:80", "", "12-10:1000 12-11:1000")]
    [InlineData("12-09:80", "12-11:5", "12-10:1000 12-11:1300")]
    [InlineData("", "12-04:3 12-09:6 12-12:9", "12-10:1100 12-11:1100")]
    public async Task GetValues_UsesLastCloseBeforePeriodOfEachSecurity(string shareCloses, string fundCloses, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:500:0:*", cancellationToken);
        await AddTradesAsync(api, id, _fundId, "12-01:100:200:0:*", cancellationToken);
        await AddClosesAsync(api, _shareId, shareCloses, cancellationToken);
        await AddClosesAsync(api, _fundId, fundCloses, cancellationToken);

        // Act
        AccountValue[] values = await api.GetAsync<AccountValue[]>($"/api/accounts/{id}/values?from=2026-12-10&to=2026-12-11", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', values.Select(value => Format($"{value.Date:MM-dd}:{value.Securities:0.##}"))));
    }

    /*
     * Этот тест проверяет, что за долгий период точек не больше предела, а последняя приходится на последний день.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetValues_LimitsPoints()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        SaveTradeRequest trade = new() { AccountId = id, SecurityId = _shareId, Date = new DateOnly(2020, 1, 1), Quantity = 1, Amount = 50m };
        await CreateTradeAsync(api, trade, cancellationToken);

        // Act
        AccountValue[] values = await api.GetAsync<AccountValue[]>($"/api/accounts/{id}/values?from=0001-01-01&to={TODAY}", cancellationToken);

        // Assert
        Assert.True(values.Length is > 300 and <= BudgetLimits.VALUE_HISTORY_MAX_POINTS && values[^1].Date == new DateOnly(2026, 12, 20));
    }

    /*
     * Этот тест проверяет остаток по дням и начальный остаток отчёта: сделки меняют деньги счёта вместе с операциями.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetReport_CountsTrades()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 1000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:1:100:0 12-10:1:200:0", cancellationToken);
        await api.CreateOperationAsync(
            new SaveOperationRequest() { Kind = OperationKind.Income, Date = new DateOnly(2026, 12, 12), Amount = 30m, AccountId = id },
            cancellationToken);

        // Act
        AccountReport report = await api.GetAsync<AccountReport>($"/api/accounts/{id}/report?from=2026-12-05&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal((900m, 730m, new DateOnly(2026, 12, 1)), (report.OpeningBalance, report.ClosingBalance, report.FirstOperationOn));
    }

    /*
     * Этот тест проверяет «Поток»: перевод на брокерский счёт — отдельная линия, а не расход, дивиденды — обычный доход,
     * а общий остаток включает свободные деньги и бумаги. Из сделки в изменение остатка попадает только комиссия.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_ShowsBrokerageMoneySeparately()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid cardId = await api.CreateAccountAsync("Карта", 5000m, cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        DateOnly date = new(2026, 12, 10);
        await api.CreateOperationAsync(
            new SaveOperationRequest() { Kind = OperationKind.Transfer, Date = date, Amount = 1000m, AccountId = cardId, TargetAccountId = id },
            cancellationToken);
        await api.CreateOperationAsync(
            new SaveOperationRequest() { Kind = OperationKind.Transfer, Date = date, Amount = 100m, AccountId = id, TargetAccountId = cardId },
            cancellationToken);
        await api.CreateOperationAsync(
            new SaveOperationRequest() { Kind = OperationKind.Income, Date = date, Amount = 40m, AccountId = id },
            cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-11:10:500:15", cancellationToken);

        // Act
        FlowReport flow = await api.GetAsync<FlowReport>($"/api/reports/flow?from=2026-12-01&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(
            (40m, 0m, new AccountKindFlow(AccountKinds.BROKERAGE, 100m, 1000m, IsOwnMoney: true), 5000m, 5025m),
            (flow.Income.Sum(total => total.Amount), flow.Expenses.Sum(total => total.Amount), Assert.Single(flow.AccountKinds), flow.OpeningBalance, flow.ClosingBalance));
    }

    /*
     * Этот тест проверяет общий остаток по дням: в него входят деньги и бумаги всех брокерских счетов, а кредитный счёт не входит.
     * В дни после последней цены остаток остаётся прежним.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetBalance_IncludesBrokerageAccounts()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        _ = await api.CreateAccountAsync("Карта", 5000m, cancellationToken);
        using HttpResponseMessage credit = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/accounts", cancellationToken, new SaveCreditAccountRequest() { Name = "Кредитка", OpeningBalance = -300m, Limit = 1000m });
        Guid firstId = await CreateAccountAsync(api, 1000m, cancellationToken);
        Guid secondId = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, firstId, _shareId, "12-18:10:500:0", cancellationToken);
        await AddTradesAsync(api, secondId, _shareId, "12-19:1:50:0:*", cancellationToken);
        await AddClosesAsync(api, _shareId, "12-18:60 12-19:64", cancellationToken);
        await api.Quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 64m, _pricedAt)], cancellationToken);

        // Act
        DailyBalance[] balances = await api.GetAsync<DailyBalance[]>("/api/reports/balance?from=2026-12-17&to=2026-12-21", cancellationToken);

        // Assert
        Assert.Equal([6000m, 6100m, 6204m, 6292m, 6292m], balances.Select(balance => balance.Balance));
    }

    /*
     * Этот тест проверяет, что общий остаток «Потока» на сегодня равен сумме счетов из списка.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_MatchesAccounts()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        _ = await api.CreateAccountAsync("Карта", 5000m, cancellationToken);
        Guid id = await CreateAccountAsync(api, 1000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:500:5 12-20:-3:200:2", cancellationToken);
        await AddClosesAsync(api, _shareId, "12-20:70", cancellationToken);
        await api.Quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 64m, _pricedAt)], cancellationToken);
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>($"/api/accounts?on={TODAY}", cancellationToken);

        // Act
        FlowReport flow = await api.GetAsync<FlowReport>($"/api/reports/flow?from=2026-12-01&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(accounts.Sum(account => account.TotalValue), flow.ClosingBalance);
    }

    /*
     * Этот тест проверяет доход и расход от продаж: прибыль считается от средней цены за вычетом комиссий и только в день продажи.
     * У счёта и в «Потоке» суммы одинаковы.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-01:10:1000:0 12-10:-10:1300:0", "300/0")]
    [InlineData("12-01:10:1000:20 12-10:-10:1300:30", "250/0")]
    [InlineData("12-01:10:1000:0 12-10:-4:520:0", "120/0")]
    [InlineData("12-01:10:1000:0 12-10:-10:900:0", "0/100")]
    [InlineData("12-01:10:1000:0 12-10:-5:600:0 12-11:-5:450:0", "100/50")]
    [InlineData("12-01:10:1000:0:* 12-10:-10:1300:0:*", "300/0")]
    [InlineData("11-01:10:1000:0 11-20:-10:1300:0", "0/0")]
    [InlineData("12-01:10:1000:0", "0/0")]
    public async Task GetReports_ReturnSaleProfit(string trades, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 2000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);
        AccountReport account = await api.GetAsync<AccountReport>($"/api/accounts/{id}/report?from=2026-12-01&to={TODAY}", cancellationToken);

        // Act
        FlowReport flow = await api.GetAsync<FlowReport>($"/api/reports/flow?from=2026-12-01&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(
            (expected, expected),
            (Format($"{account.SaleProfit:0}/{account.SaleLoss:0}"), Format($"{flow.SaleProfit:0}/{flow.SaleLoss:0}")));
    }

    /*
     * Этот тест проверяет, что прибыль указана у продаж, а у покупок её нет.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetTrades_ReturnsProfitOfSales()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 2000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:10:1000:0 12-10:-4:520:5 12-11:-6:500:0", cancellationToken);

        // Act
        TradeDetails[] trades = await api.GetAsync<TradeDetails[]>($"/api/accounts/{id}/trades", cancellationToken);

        // Assert
        Assert.Equal([-100m, 115m, null], trades.Select(trade => trade.Profit));
    }

    /*
     * Этот тест проверяет итоги за всё время: внесено, выведено, заработано и сделки, которых не хватает. Перевод вносит 1000 и выводит 300,
     * дивиденды приносят 40, расход забирает 10. Деньги за сделки из выписки сами заработком не считаются, пока сделки не записаны.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", "", "1000 300 30 0")]
    [InlineData("12-01:10:500:0 12-10:-10:600:0", "", "1000 300 130 0")]
    [InlineData("12-01:10:500:0", "", "1000 300 230 0")]
    [InlineData("12-01:10:500:0:*", "", "1500 300 230 0")]
    [InlineData("", "-500 600", "1000 300 30 1100")]
    [InlineData("12-01:10:500:0:* 12-10:-10:600:0:*", "-500 600", "1000 300 130 0")]
    [InlineData("12-01:10:500:0:*", "-500", "1000 300 230 0")]
    public async Task GetAccounts_ReturnsLifetimeTotals(string trades, string tradeMoney, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid cardId = await api.CreateAccountAsync("Карта", 5000m, cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        DateOnly date = new(2026, 12, 1);
        SaveOperationRequest[] operations =
        [
            new() { Kind = OperationKind.Transfer, Date = date, Amount = 1000m, AccountId = cardId, TargetAccountId = id },
            new() { Kind = OperationKind.Transfer, Date = date, Amount = 300m, AccountId = id, TargetAccountId = cardId },
            new() { Kind = OperationKind.Income, Date = date, Amount = 40m, AccountId = id },
            new() { Kind = OperationKind.Expense, Date = date, Amount = 10m, AccountId = id },
        ];
        foreach (SaveOperationRequest operation in operations)
        {
            await api.CreateOperationAsync(operation, cancellationToken);
        }

        await AddTradeMoneyAsync(api, id, tradeMoney, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);
        await AddClosesAsync(api, _shareId, "12-19:70", cancellationToken);

        // Act
        BrokerageAccountDetails account = await GetAccountAsync(api, cancellationToken);

        // Assert
        Assert.Equal(expected, Format($"{account.Deposited:0} {account.Withdrawn:0} {account.Earned:0} {account.UnknownTrades:0}"));
    }

    /*
     * Этот тест проверяет прибыль с комиссией и без неё. После продажи части бумаг остаётся такая же часть комиссии.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-01:10:500:20", 20, 200, 220)]
    [InlineData("12-01:10:500:20 12-02:-5:300:7", 10, 100, 110)]
    [InlineData("12-01:10:500:0", 0, 220, 220)]
    public async Task GetHoldings_ReturnsProfitWithAndWithoutFees(string trades, decimal fees, decimal profit, decimal profitBeforeFees)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 1000m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);
        await api.Quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 64m, _pricedAt)], cancellationToken);

        // Act
        HoldingDetails[] holdings = await api.GetAsync<HoldingDetails[]>($"/api/accounts/{id}/holdings?on={TODAY}", cancellationToken);

        // Assert
        Assert.Equal([(fees, profit, profitBeforeFees)], holdings.Select(holding => (holding.Fees, holding.Profit, holding.ProfitBeforeFees)));
    }

    /*
     * Этот тест проверяет, что сделка, после которой бумаг не хватило бы на какую-то из продаж, не сохраняется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", "12-10:-1:10:0", HttpStatusCode.BadRequest)]
    [InlineData("12-10:5:10:0", "12-11:-5:10:0", HttpStatusCode.OK)]
    [InlineData("12-10:5:10:0", "12-11:-6:10:0", HttpStatusCode.BadRequest)]
    [InlineData("12-10:5:10:0", "12-09:-1:10:0", HttpStatusCode.BadRequest)]
    [InlineData("12-10:5:10:0 12-15:-5:10:0", "12-12:-1:10:0", HttpStatusCode.BadRequest)]
    public async Task CreateTrade_ChecksQuantity(string existing, string trade, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, existing, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/trades", cancellationToken, ParseTrade(id, _shareId, trade));

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что покупку нельзя уменьшить, перенести на другую бумагу или сделать позже, если после этого не хватит на продажу.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(1, "12-10:5:10:0", HttpStatusCode.NoContent)]
    [InlineData(1, "12-10:4:10:0", HttpStatusCode.NoContent)]
    [InlineData(1, "12-10:3:10:0", HttpStatusCode.BadRequest)]
    [InlineData(1, "12-16:5:10:0", HttpStatusCode.BadRequest)]
    [InlineData(3, "12-10:5:10:0", HttpStatusCode.BadRequest)]
    public async Task UpdateTrade_ChecksQuantity(int securityNumber, string changed, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        Guid tradeId = await CreateTradeAsync(api, ParseTrade(id, _shareId, "12-10:5:10:0"), cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-15:-4:10:0", cancellationToken);
        Guid securityId = securityNumber == 1 ? _shareId : _fundId;

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Put, $"/api/trades/{tradeId}", cancellationToken, ParseTrade(id, securityId, changed));

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что покупку, бумаги из которой уже проданы, удалить нельзя, а остальные сделки можно.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", HttpStatusCode.NoContent)]
    [InlineData("12-15:-4:10:0", HttpStatusCode.Conflict)]
    [InlineData("12-11:4:10:0 12-15:-4:10:0", HttpStatusCode.NoContent)]
    public async Task DeleteTrade_ChecksQuantity(string others, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        Guid tradeId = await CreateTradeAsync(api, ParseTrade(id, _shareId, "12-10:5:10:0"), cancellationToken);
        await AddTradesAsync(api, id, _shareId, others, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Delete, $"/api/trades/{tradeId}", cancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что сделка с неверными данными не сохраняется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-10:1:0:0")]
    [InlineData("12-10:1:10.001:0")]
    [InlineData("12-10:1:10:-1")]
    [InlineData("12-10:0:10:0")]
    public async Task CreateTrade_RefusesInvalidData(string trade)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/trades", cancellationToken, ParseTrade(id, _shareId, trade));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что сделка в далёком будущем не сохраняется.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateTrade_RefusesFutureDate()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        DateOnly date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post,
            "/api/trades",
            cancellationToken,
            new SaveTradeRequest() { AccountId = id, SecurityId = _shareId, Date = date, Quantity = 1, Amount = 10m });

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что сделка на обычном счёте не сохраняется.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task CreateTrade_RefusesOrdinaryAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await api.CreateAccountAsync("Карта", 0m, cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/trades", cancellationToken, ParseTrade(id, _shareId, "12-10:1:10:0"));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что чужих сделок не видно и изменить их нельзя.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Trades_AreHiddenFromOtherUsers()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        Guid tradeId = await CreateTradeAsync(api, ParseTrade(id, _shareId, "12-10:1:10:0"), cancellationToken);
        string stranger = api.CreateToken(Guid.NewGuid().ToString());

        // Act
        using HttpResponseMessage list = await api.SendAsync(HttpMethod.Get, $"/api/accounts/{id}/trades", stranger, cancellationToken);
        using HttpResponseMessage deletion = await api.SendAsync(HttpMethod.Delete, $"/api/trades/{tradeId}", stranger, cancellationToken);

        // Assert
        Assert.Equal(("[]", HttpStatusCode.NotFound), (await list.Content.ReadAsStringAsync(cancellationToken), deletion.StatusCode));
    }

    /*
     * Этот тест проверяет, что счёт со сделками нельзя удалить и сделать обычным, а счёт с бумагами нельзя закрыть.
     * После продажи всех бумаг пустой счёт закрывается.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-01:1:10:0:*", "Conflict BadRequest Conflict")]
    [InlineData("12-01:1:10:0 12-02:-1:10:0", "Conflict BadRequest NoContent")]
    [InlineData("", "NoContent NoContent NoContent")]
    public async Task Account_WithTrades_IsProtected(string trades, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, trades, cancellationToken);

        // Act
        using HttpResponseMessage closing = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}/closed?on={TODAY}", cancellationToken);
        using HttpResponseMessage change = await api.SendAsUserAsync(
            HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, new SaveAccountRequest() { Name = "Обычный" });
        using HttpResponseMessage deletion = await api.SendAsUserAsync(HttpMethod.Delete, $"/api/accounts/{id}", cancellationToken);

        // Assert
        Assert.Equal(expected, $"{deletion.StatusCode} {change.StatusCode} {closing.StatusCode}");
    }

    /*
     * Этот тест проверяет, что счёт со сделками нельзя сделать обычным и при загрузке выписки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_ReturnsBadRequest_WhenKindOfAccountWithTradesChanges()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        Guid id = await CreateAccountAsync(api, 0m, cancellationToken);
        await AddTradesAsync(api, id, _shareId, "12-01:1:10:0", cancellationToken);
        ImportAccountRequest account = new()
        {
            Number = StatementFile.ACCOUNT,
            AccountId = id,
            Settings = new SaveAccountRequest() { Name = "Обычный" },
        };
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(new StatementRow()),
            Today = DateOnly.Parse(TODAY, CultureInfo.InvariantCulture),
            Accounts = [account],
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/statements/alfa-bank", cancellationToken, request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /*
     * Этот тест проверяет поиск по коду, ISIN и названию: совпавшая по коду бумага первая, акции раньше остальных.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("fund", "FUND")]
    [InlineData("пример", "SHARE FUND BOND")]
    [InlineData("ПРИМЕР облигация", "BOND")]
    [InlineData("ru000bond", "BOND")]
    [InlineData("нет", "")]
    public async Task SearchSecurities_ReturnsMatches(string text, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);

        // Act
        SecurityDetails[] found = await api.GetAsync<SecurityDetails[]>($"/api/securities?text={Uri.EscapeDataString(text)}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', found.Select(security => security.Code)));
    }

    /*
     * Этот тест проверяет цены бумаги: последние заменяют сохранённые за тот же день, купонный доход не входит, дни вне периода не выдаются.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("2026-12-01", TODAY, true, "12-17:60,60,60,60 12-20:66,75,63,72")]
    [InlineData("2026-12-18", TODAY, true, "12-20:66,75,63,72")]
    [InlineData("2026-12-01", "2026-12-19", true, "12-17:60,60,60,60")]
    [InlineData("2026-12-18", TODAY, false, "12-20:64,64,64,64")]
    public async Task GetCandles_ReturnsDaysAndLastPrices(string from, string to, bool hasDayPrices, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        await AddClosesAsync(api, _bondId, "12-17:60 12-20:64", cancellationToken);
        Quote quote = new("BOND", 72m, 5m, 64m, _pricedAt, 66m, 75m, 63m);
        await api.Quotes.SaveAsync([hasDayPrices ? quote : quote with { Open = null, High = null, Low = null }], cancellationToken);

        // Act
        SecurityCandle[] candles = await api.GetAsync<SecurityCandle[]>($"/api/securities/{_bondId}/candles?from={from}&to={to}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', candles.Select(candle =>
            Format($"{candle.Date:MM-dd}:{candle.Open:0.##},{candle.High:0.##},{candle.Low:0.##},{candle.Close:0.##}"))));
    }

    /*
     * Этот тест проверяет место последней цены среди сохранённых: дни идут по возрастанию, и ни один не повторяется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("", "12-20:72")]
    [InlineData("12-17:60", "12-17:60 12-20:72")]
    [InlineData("12-17:60 12-21:65", "12-17:60 12-20:72 12-21:65")]
    [InlineData("12-20:64 12-21:65", "12-20:72 12-21:65")]
    [InlineData("12-21:65 12-22:66", "12-20:72 12-21:65 12-22:66")]
    public async Task GetCandles_PlacesLastPriceByDay(string closes, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);
        await AddClosesAsync(api, _bondId, closes, cancellationToken);
        await api.Quotes.SaveAsync([new Quote("BOND", 72m, 5m, 64m, _pricedAt, 66m, 75m, 63m)], cancellationToken);

        // Act
        SecurityCandle[] candles = await api.GetAsync<SecurityCandle[]>(
            $"/api/securities/{_bondId}/candles?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', candles.Select(candle => Format($"{candle.Date:MM-dd}:{candle.Close:0.##}"))));
    }

    /*
     * Этот тест проверяет, что у неизвестной бумаги цен нет, а перевёрнутый период отклоняется.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("2026-12-01", HttpStatusCode.OK)]
    [InlineData("2026-12-31", HttpStatusCode.BadRequest)]
    public async Task GetCandles_ChecksRequest(string from, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(cancellationToken);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Get, $"/api/securities/{Guid.NewGuid()}/candles?from={from}&to={TODAY}", cancellationToken);

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task<ApiFixture> StartAsync(CancellationToken cancellationToken)
    {
        ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await api.ExecuteAsync(async provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            context.Securities.AddRange(
                CreateSecurity(_shareId, "SHARE", SecurityKind.Share, "Пример акция"),
                CreateSecurity(_bondId, "BOND", SecurityKind.Bond, "Пример облигация"),
                CreateSecurity(_fundId, "FUND", SecurityKind.Fund, "Пример фонд"));

            return await context.SaveChangesAsync(cancellationToken);
        });

        return api;
    }

    private static SecurityEntity CreateSecurity(Guid id, string code, SecurityKind kind, string name)
    {
        return new SecurityEntity() { Id = id, Code = code, Kind = kind, Name = name, FullName = name, Isin = $"RU000{code}" };
    }

    private static async Task<Guid> CreateAccountAsync(ApiFixture api, decimal openingBalance, CancellationToken cancellationToken)
    {
        SaveAccountRequest request = new SaveBrokerageAccountRequest() { Name = "Брокерский", OpeningBalance = openingBalance };
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/accounts", cancellationToken, System.Text.Json.JsonSerializer.SerializeToNode(request));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<Guid>(cancellationToken);
    }

    private static async Task<BrokerageAccountDetails> GetAccountAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>($"/api/accounts?on={TODAY}", cancellationToken);

        return accounts.OfType<BrokerageAccountDetails>().Single();
    }

    // Сделки записаны через пробел: день, количество (минус — продажа), сумма, комиссия и «*», если сделка не меняет деньги.
    private static async Task AddTradesAsync(ApiFixture api, Guid accountId, Guid securityId, string trades, CancellationToken cancellationToken)
    {
        foreach (string trade in trades.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            await CreateTradeAsync(api, ParseTrade(accountId, securityId, trade), cancellationToken);
        }
    }

    private static async Task<Guid> CreateTradeAsync(ApiFixture api, SaveTradeRequest trade, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/trades", cancellationToken, trade);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<Guid>(cancellationToken);
    }

    private static SaveTradeRequest ParseTrade(Guid accountId, Guid securityId, string trade)
    {
        string[] parts = trade.Split(':');
        int quantity = int.Parse(parts[1], CultureInfo.InvariantCulture);

        return new SaveTradeRequest()
        {
            AccountId = accountId,
            SecurityId = securityId,
            Date = ParseDay(parts[0]),
            Kind = quantity < 0 ? TradeKind.Sell : TradeKind.Buy,
            Quantity = Math.Abs(quantity),
            Amount = decimal.Parse(parts[2], CultureInfo.InvariantCulture),
            Fee = decimal.Parse(parts[3], CultureInfo.InvariantCulture),
            AffectsMoney = parts.Length < 5,
        };
    }

    // Деньги за сделки из выписки записаны через пробел: у покупки сумма с минусом.
    private static Task<int> AddTradeMoneyAsync(ApiFixture api, Guid accountId, string amounts, CancellationToken cancellationToken)
    {
        return api.ExecuteAsync(async provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            Guid userId = context.Accounts.Single(account => account.Id == accountId).UserId;
            context.Operations.AddRange(amounts
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(amount => decimal.Parse(amount, CultureInfo.InvariantCulture))
                .Select(amount => new OperationEntity()
                {
                    Id = Guid.CreateVersion7(),
                    UserId = userId,
                    AccountId = accountId,
                    Kind = amount > 0 ? OperationKind.Income : OperationKind.Expense,
                    Date = new DateOnly(2026, 12, 1),
                    Amount = Math.Abs(amount),
                    IsTrade = true,
                }));

            return await context.SaveChangesAsync(cancellationToken);
        });
    }

    // Цены закрытия записаны через пробел: день и цена.
    private static Task<int> AddClosesAsync(ApiFixture api, Guid securityId, string closes, CancellationToken cancellationToken)
    {
        return api.ExecuteAsync(provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            context.SecurityPrices.AddRange(closes
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(close => close.Split(':'))
                .Select(parts => new SecurityPriceEntity()
                {
                    SecurityId = securityId,
                    Date = ParseDay(parts[0]),
                    Price = decimal.Parse(parts[1], CultureInfo.InvariantCulture),
                    Open = decimal.Parse(parts[1], CultureInfo.InvariantCulture),
                    High = decimal.Parse(parts[1], CultureInfo.InvariantCulture),
                    Low = decimal.Parse(parts[1], CultureInfo.InvariantCulture),
                }));

            return context.SaveChangesAsync(cancellationToken);
        });
    }

    private static DateOnly ParseDay(string day)
    {
        return DateOnly.ParseExact($"2026-{day}", "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string Format(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }
}
