/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется выбор между последней ценой из хранилища и ценой закрытия из базы.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Цена закрытия за более поздний день важнее последней цены, а за тот же или более ранний — нет.
 * 2. Устаревшая последняя цена не влияет ни на стоимость по дням, ни на поиск бумаг, ни на свечи.
 * 3. Если последние цены не старше цен закрытия, лишних запросов цен закрытия нет.
 */

using System.Data.Common;
using System.Globalization;
using System.Net.Http.Json;
using Janus.Api.Services;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Janus.Api.Tests;

public partial class StalePricesTests
{
    private static readonly Guid _shareId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid _bondId = Guid.Parse("00000000-0000-0000-0000-000000000002");

    // Последняя цена известна за 10 декабря.
    private static readonly DateTimeOffset _pricedAt = new(2026, 12, 10, 15, 0, 0, TimeSpan.FromHours(3));

    /*
     * Этот тест проверяет цену и её время в списке бумаг счёта: важна та, что относится к более позднему торговому дню,
     * а за один и тот же день — последняя цена.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("12-09:60", "12-10 72")]
    [InlineData("12-10:60", "12-10 72")]
    [InlineData("12-09:60 12-11:50", "12-11 50")]
    [InlineData("12-11:50 12-18:40", "12-18 40")]
    public async Task GetHoldings_UsesPriceOfLaterDay(string closes, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync(closes, cancellationToken);
        Guid id = await AddHoldingAsync(api, cancellationToken);

        // Act
        HoldingDetails[] holdings = await api.GetAsync<HoldingDetails[]>($"/api/accounts/{id}/holdings?on=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', holdings.Select(holding => Format($"{holding.Security.PricedAt:MM-dd} {holding.Security.Price:0.##}"))));
    }

    /*
     * Этот тест проверяет, что последний день на графике стоимости оценён по той же цене, что и список бумаг,
     * а устаревшая последняя цена не заменяет и прошлые дни.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetValues_IgnoresStaleQuote()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync("12-10:60 12-11:50", cancellationToken);
        Guid id = await AddHoldingAsync(api, cancellationToken);

        // Act
        AccountValue[] values = await api.GetAsync<AccountValue[]>($"/api/accounts/{id}/values?from=2026-12-10&to=2026-12-12", cancellationToken);

        // Assert
        Assert.Equal("12-10:600 12-11:500 12-12:500", string.Join(' ', values.Select(value => Format($"{value.Date:MM-dd}:{value.Securities:0.##}"))));
    }

    /*
     * Этот тест проверяет, что поиск бумаг показывает более новую цену закрытия.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task SearchSecurities_IgnoresStaleQuote()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync("12-11:50", cancellationToken);

        // Act
        SecurityDetails[] found = await api.GetAsync<SecurityDetails[]>("/api/securities?text=share", cancellationToken);

        // Assert
        Assert.Equal([50m], found.Select(security => security.Price));
    }

    /*
     * Этот тест проверяет, что устаревшая последняя цена не заменяет свечу своего дня.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetCandles_IgnoresStaleQuote()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await StartAsync("12-10:60 12-11:50", cancellationToken);

        // Act
        SecurityCandle[] candles = await api.GetAsync<SecurityCandle[]>(
            $"/api/securities/{_shareId}/candles?from=2026-12-01&to=2026-12-20", cancellationToken);

        // Assert
        Assert.Equal("12-10:60 12-11:50", string.Join(' ', candles.Select(candle => Format($"{candle.Date:MM-dd}:{candle.Close:0.##}"))));
    }

    /*
     * Этот тест проверяет число запросов к базе: пока последние цены не старше цен закрытия, его нет,
     * а для устаревших цен всех бумаг нужен один.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(10, 0)]
    [InlineData(11, 1)]
    public async Task GetPrices_QueriesClosesOnlyForStaleQuotes(int historyTillDay, int expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using SqliteConnection connection = new("DataSource=:memory:");
        await connection.OpenAsync(cancellationToken);
        CommandCounter counter = new();
        await using JanusBudgetContext context = new(
            new DbContextOptionsBuilder<JanusBudgetContext>().UseSqlite(connection).AddInterceptors(counter).Options);
        await context.Database.EnsureCreatedAsync(cancellationToken);
        DateOnly historyTill = new(2026, 12, historyTillDay);
        SecurityEntity[] securities =
        [
            CreateSecurity(_shareId, "SHARE", SecurityKind.Share, historyTill),
            CreateSecurity(_bondId, "BOND", SecurityKind.Bond, historyTill),
        ];
        FakeQuoteStore quotes = new();
        await quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 70m, _pricedAt), new Quote("BOND", 950m, 5m, 940m, _pricedAt)], cancellationToken);
        Portfolio portfolio = new(context, quotes, NullLogger<Portfolio>.Instance);
        counter.Count = 0;

        // Act
        await portfolio.GetPricesAsync(securities, cancellationToken);

        // Assert
        Assert.Equal(expected, counter.Count);
    }

    // Создаёт бумагу с последней ценой 72 за 10 декабря и ценами закрытия, записанными через пробел: день и цена.
    private static async Task<ApiFixture> StartAsync(string closes, CancellationToken cancellationToken)
    {
        ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await api.Quotes.SaveAsync([new Quote("SHARE", 72m, 0m, 70m, _pricedAt, 71m, 75m, 69m)], cancellationToken);
        SecurityPriceEntity[] prices = closes
            .Split(' ')
            .Select(close => close.Split(':'))
            .Select(parts => CreateClose(
                DateOnly.ParseExact($"2026-{parts[0]}", "yyyy-MM-dd", CultureInfo.InvariantCulture),
                decimal.Parse(parts[1], CultureInfo.InvariantCulture)))
            .ToArray();
        await api.ExecuteAsync(async provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            context.Securities.Add(CreateSecurity(_shareId, "SHARE", SecurityKind.Share, prices.Max(price => price.Date)));
            context.SecurityPrices.AddRange(prices);

            return await context.SaveChangesAsync(cancellationToken);
        });

        return api;
    }

    private static async Task<Guid> AddHoldingAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        SaveAccountRequest account = new SaveBrokerageAccountRequest() { Name = "Брокерский" };
        using HttpResponseMessage created = await api.SendAsUserAsync(
            HttpMethod.Post, "/api/accounts", cancellationToken, System.Text.Json.JsonSerializer.SerializeToNode(account));
        created.EnsureSuccessStatusCode();
        Guid accountId = await created.Content.ReadFromJsonAsync<Guid>(cancellationToken);
        SaveTradeRequest trade = new()
        {
            AccountId = accountId,
            SecurityId = _shareId,
            Date = new DateOnly(2026, 12, 1),
            Kind = TradeKind.Buy,
            Quantity = 10,
            Amount = 500m,
        };
        using HttpResponseMessage bought = await api.SendAsUserAsync(HttpMethod.Post, "/api/trades", cancellationToken, trade);
        bought.EnsureSuccessStatusCode();

        return accountId;
    }

    private static SecurityEntity CreateSecurity(Guid id, string code, SecurityKind kind, DateOnly historyTill)
    {
        return new SecurityEntity()
        {
            Id = id,
            Code = code,
            Kind = kind,
            Name = code,
            FullName = code,
            HistoryFrom = new DateOnly(2025, 12, 1),
            HistoryTill = historyTill,
        };
    }

    private static SecurityPriceEntity CreateClose(DateOnly date, decimal price)
    {
        return new SecurityPriceEntity() { SecurityId = _shareId, Date = date, Price = price, Open = price, High = price, Low = price };
    }

    private static string Format(FormattableString text)
    {
        return text.ToString(CultureInfo.InvariantCulture);
    }

    // Считает запросы на чтение.
    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Count { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Count++;

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
