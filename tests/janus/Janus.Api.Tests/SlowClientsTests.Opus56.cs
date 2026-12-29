/*
 * Этот файл сгенерирован с помощью Claude Opus (5.6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется порядок чтения из базы и отправки ответа в API, которые отдают наборы потоком.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Ответ начинает уходить клиенту, только когда все данные уже прочитаны из базы.
 */

using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class SlowClientsTests
{
    private const int DAYS = 365;

    private static readonly Guid _securityId = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid _brokerageId = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid _cardId = Guid.Parse("00000000-0000-0000-0000-000000000003");

    /*
     * Этот тест проверяет, что при отправке ответа чтение из базы уже закончено, а значит, соединение свободно.
     * Вместо {account} подставляется брокерский счёт, по которому есть операции и сделки.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("/api/securities?text=share")]
    [InlineData("/api/securities/00000000-0000-0000-0000-000000000001/candles?from=2026-01-01&to=2026-12-31")]
    [InlineData("/api/accounts/{account}/holdings?on=2026-12-31")]
    [InlineData("/api/accounts/{account}/trades")]
    [InlineData("/api/accounts/{account}/values?from=2026-01-01&to=2026-12-31")]
    [InlineData("/api/accounts?on=2026-12-31")]
    [InlineData("/api/operations?from=2026-01-01&to=2026-12-31")]
    [InlineData("/api/operations/same-title?kind=Expense&title=x")]
    [InlineData("/api/categories")]
    [InlineData("/api/mcc")]
    [InlineData("/api/reports/balance?from=2026-01-01&to=2026-12-31")]
    [InlineData("/api/reports/balance?from=2026-01-01&to=2026-12-31&accountId={account}")]
    public async Task Response_IsSent_AfterDataIsRead(string uri)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, cancellationToken);

        // Act
        await api.GetAsync<JsonElement[]>(uri.Replace("{account}", _brokerageId.ToString()), cancellationToken);

        // Assert
        Assert.False(api.Sending.HasSentWhileReading);
    }

    /*
     * Сервер отправляет ответ частями примерно по 15 КБ. Поэтому наборы здесь длинные: короткий ушёл бы одной частью уже после чтения,
     * и тест ничего бы не заметил.
     */
    private static Task<int> FillAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.ExecuteAsync(async provider =>
        {
            JanusBudgetContext context = provider.GetRequiredService<JanusBudgetContext>();
            context.Securities.Add(new SecurityEntity()
            {
                Id = _securityId,
                Code = "SHARE",
                Kind = SecurityKind.Share,
                Name = "Пример акция",
                FullName = "Пример акция",
                Isin = "RU000SHARE",
            });
            context.Accounts.AddRange(
                new AccountEntity() { Id = _brokerageId, UserId = api.UserId, Name = "Брокерский", OpeningBalance = 1_000_000_000m },
                new AccountEntity() { Id = _cardId, UserId = api.UserId, Name = "Карта", OpeningBalance = 1_000_000_000m });
            context.Set<BrokerageAccountEntity>().Add(new BrokerageAccountEntity() { Id = _brokerageId });

            for (int day = 0; day < DAYS; day++)
            {
                AddDay(context, api.UserId, day);
            }

            return await context.SaveChangesAsync(cancellationToken);
        });
    }

    // Добавляет счёт, категорию, цену бумаги, сделку и по операции на каждый из двух счетов.
    private static void AddDay(JanusBudgetContext context, Guid userId, int day)
    {
        DateOnly date = new DateOnly(2026, 1, 1).AddDays(day);
        CategoryEntity category = new()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            Kind = OperationKind.Expense,
            Name = $"Категория с длинным названием {day}",
        };

        context.Categories.Add(category);
        context.Accounts.Add(new AccountEntity() { Id = Guid.CreateVersion7(), UserId = userId, Name = $"Счёт {day}" });
        context.SecurityPrices.Add(new SecurityPriceEntity()
        {
            SecurityId = _securityId,
            Date = date,
            Price = 50m,
            Open = 50m,
            High = 50m,
            Low = 50m,
        });
        context.Trades.Add(new TradeEntity()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            AccountId = _brokerageId,
            SecurityId = _securityId,
            Kind = TradeKind.Buy,
            Date = date,
            Quantity = 1,
            Amount = 50m,
            AffectsMoney = true,
        });
        context.Operations.AddRange(new Guid[] { _brokerageId, _cardId }.Select(accountId => new OperationEntity()
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            AccountId = accountId,
            CategoryId = category.Id,
            Kind = OperationKind.Expense,
            Date = date,
            Amount = 10.01m,
            Title = "x",
        }));
    }
}
