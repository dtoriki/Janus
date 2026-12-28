/*
 * Этот файл сгенерирован с помощью Claude Opus (5.6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс CreditLedger через API бюджета.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Операция гасит только долг, остальное — пополнение, покупка сначала тратит свои деньги.
 * 2. Эти суммы одинаковы в списке, в карточке операции и в поиске.
 * 3. Деньги сверх долга входят в общий остаток по дням.
 * 4. «Поток» считает только изменение долга, и изменение своих денег складывается из его частей.
 */

using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class CreditLedgerTests
{
    private const string PERIOD = "from=2026-12-01&to=2026-12-20";

    private static readonly DateOnly _day = new(2026, 12, 10);

    /*
     * Этот тест проверяет, сколько каждая операция добавила к долгу и сколько погасила. Операции одного дня идут по порядку.
     * Первая буква — вид: «t» перевод на кредитный счёт, «f» с него, «e» покупка, «i» доход.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(-10, "t40", "0/10")]
    [InlineData(-10, "t10", "0/10")]
    [InlineData(-10, "t5", "0/5")]
    [InlineData(0, "t40", "0/0")]
    [InlineData(-10, "t40 e50", "0/10 20/0")]
    [InlineData(-10, "t40 t5", "0/10 0/0")]
    [InlineData(30, "f50", "20/0")]
    [InlineData(-10, "i40", "0/10")]
    public async Task GetOperations_ReturnsDebtChanges(int openingBalance, string operations, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, openingBalance, operations, cancellationToken);

        // Act
        OperationDetails[] details = await api.GetAsync<OperationDetails[]>($"/api/operations?{PERIOD}&oldestFirst=true", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(' ', details.Select(operation =>
            string.Create(CultureInfo.InvariantCulture, $"{operation.Borrowed:0}/{operation.Repaid:0}"))));
    }

    /*
     * Этот тест проверяет, что карточка и поиск возвращают ту же погашенную сумму, что и список.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Repaid_IsSame_InCardAndSearch()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, -10, "t40", cancellationToken);
        OperationSearchResult found = await api.GetAsync<OperationSearchResult>("/api/operations/search?text=40", cancellationToken);

        // Act
        OperationCard card = await api.GetAsync<OperationCard>($"/api/operations/{found.Operations.Single().Id}", cancellationToken);

        // Assert
        Assert.Equal((10m, 10m), (found.Operations.Single().Repaid, card.Operation.Repaid));
    }

    /*
     * Этот тест проверяет общий остаток по дням: из ста рублей долг в десять забрал только десять, остальное осталось своим.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetBalance_KeepsMoneyOverDebt()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, -10, "t40", cancellationToken);

        // Act
        DailyBalance[] balances = await api.GetAsync<DailyBalance[]>("/api/reports/balance?from=2026-12-09&to=2026-12-11", cancellationToken);

        // Assert
        Assert.Equal([100m, 90m, 90m], balances.Select(balance => balance.Balance));
    }

    /*
     * Этот тест проверяет линии «Потока»: погашением считается только долг, а кредитными деньгами — только новый долг.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(-10, "t40", "credit 0 10")]
    [InlineData(0, "t40", "")]
    [InlineData(-10, "t40 e50", "credit 20 10")]
    public async Task GetFlow_CountsOnlyDebtChanges(int openingBalance, string operations, string expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, openingBalance, operations, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>($"/api/reports/flow?{PERIOD}", cancellationToken);

        // Assert
        Assert.Equal(expected, string.Join(',', report.AccountKinds.Select(flow =>
            string.Create(CultureInfo.InvariantCulture, $"{flow.Kind} {flow.In:0} {flow.Out:0}"))));
    }

    /*
     * Этот тест проверяет, что изменение своих денег складывается из доходов, расходов и изменения долга.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(-10, "t40 e50 i5 t30 f20")]
    [InlineData(30, "e50 t60 f10 i5")]
    public async Task GetFlow_SumsUpToBalanceChange(int openingBalance, string operations)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await FillAsync(api, openingBalance, operations, cancellationToken);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>($"/api/reports/flow?{PERIOD}", cancellationToken);

        // Assert
        decimal change = report.Income.Sum(total => total.Amount) - report.Expenses.Sum(total => total.Amount) + report.AccountKinds.Sum(flow => flow.In - flow.Out);
        Assert.Equal(report.ClosingBalance - report.OpeningBalance, change);
    }

    // Обычная карта с остатком 100 и кредитная. Все операции сделаны в один день.
    private static async Task FillAsync(ApiFixture api, int openingBalance, string operations, CancellationToken cancellationToken)
    {
        Guid card = await api.CreateAccountAsync("Карта", 100m, cancellationToken);
        SaveAccountRequest request = new SaveCreditAccountRequest() { Name = "Кредитка", OpeningBalance = openingBalance, Limit = 1000m };
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Post,
            "/api/accounts",
            cancellationToken,
            JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web));
        response.EnsureSuccessStatusCode();
        Guid credit = await response.Content.ReadFromJsonAsync<Guid>(cancellationToken);

        foreach (string operation in operations.Split(' '))
        {
            await api.CreateOperationAsync(CreateOperation(operation, card, credit), cancellationToken);
        }
    }

    private static SaveOperationRequest CreateOperation(string text, Guid card, Guid credit)
    {
        (OperationKind kind, Guid accountId, Guid? targetId) = text[0] switch
        {
            't' => (OperationKind.Transfer, card, (Guid?)credit),
            'f' => (OperationKind.Transfer, credit, card),
            'e' => (OperationKind.Expense, credit, null),
            _ => (OperationKind.Income, credit, null),
        };

        return new SaveOperationRequest()
        {
            Kind = kind,
            Date = _day,
            Amount = decimal.Parse(text[1..], CultureInfo.InvariantCulture),
            AccountId = accountId,
            TargetAccountId = targetId,
        };
    }
}
