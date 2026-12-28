/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы StatementImporter, TransferLinker, BudgetReader и BudgetWriter: деньги за сделки с бумагами на брокерском счёте.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Списание и поступление за сделки узнаются только на брокерском счёте.
 * 2. В доходы и расходы «Потока» и счёта они не входят, а остаток счёта меняют.
 * 3. С категорией или с другим видом операция становится обычной.
 * 4. Операции, загруженные без признака, получают его при повторной загрузке.
 * 5. Вывод денег на другой свой счёт становится переводом.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class StatementTradesTests
{
    private const string URI = "/api/statements/alfa-bank";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _bought = new()
    {
        Account = StatementFile.OTHER_ACCOUNT,
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Исполнение поручений на сделки с финансовыми инструментами",
        Amount = "500",
    };

    private static readonly StatementRow _sold = _bought with { Kind = "Пополнение", Category = "Пополнения", Amount = "200" };

    private static readonly StatementRow _coupon = _sold with { Description = "Погашение купона", Amount = "30" };

    private static readonly StatementRow _withdrawn = _bought with { Description = "Внутрибанк. переводы в валюте РФ", Amount = "70" };

    /*
     * Этот тест проверяет, что деньги за сделку узнаны на брокерском счёте, а такая же строка обычного счёта осталась расходом.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(StatementFile.OTHER_ACCOUNT, true)]
    [InlineData(StatementFile.ACCOUNT, false)]
    public async Task Import_MarksTrade_OnBrokerageAccount(string account, bool expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _bought with { Account = account });

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Single().IsTrade);
    }

    /*
     * Этот тест проверяет, что в «Потоке» расходов нет, доход — только купон, а деньги за сделки показаны отдельно.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetFlow_SeparatesTrades()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _bought, _sold, _coupon);

        // Act
        FlowReport report = await api.GetAsync<FlowReport>("/api/reports/flow?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal(
            (30m, 0m, new AccountKindFlow(AccountKinds.TRADES, 200m, 500m)),
            (report.Income.Sum(total => total.Amount), report.Expenses.Sum(total => total.Amount), report.AccountKinds.Single(flow => flow.Kind == AccountKinds.TRADES)));
    }

    /*
     * Этот тест проверяет, что остаток после загрузки равен указанному, а начальный остаток периода учитывает деньги за сделки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAccountReport_KeepsBalances()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _bought, _sold, _coupon);
        Guid id = (await GetAccountsAsync(api, cancellationToken)).Single().Id;

        // Act
        AccountReport report = await api.GetAsync<AccountReport>($"/api/accounts/{id}/report?from=2026-12-01&to=2026-12-31", cancellationToken);

        // Assert
        Assert.Equal((270m, 0m), (report.OpeningBalance, report.ClosingBalance));
    }

    /*
     * Этот тест проверяет, что признак сделки остаётся при правке названия и снимается, если указана категория или другой вид.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense, null, true)]
    [InlineData(OperationKind.Expense, "Инвестиции", false)]
    [InlineData(OperationKind.Income, null, false)]
    public async Task Update_KeepsTrade_UntilUserChangesIt(OperationKind kind, string? category, bool expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _bought);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        SaveOperationRequest request = new()
        {
            Kind = kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = operation.AccountId,
            Category = category,
            Title = "Облигации",
        };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, request);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Single().IsTrade);
    }

    /*
     * Этот тест проверяет, что операция, загруженная без признака, получает его при повторной загрузке.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_MarksStoredTrade_WhenRepeated()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _bought);
        await api.ExecuteAsync(services => services.GetRequiredService<JanusBudgetContext>().Operations
            .ExecuteUpdateAsync(setters => setters.SetProperty(operation => operation.IsTrade, false), cancellationToken));

        // Act
        await ImportAsync(api, cancellationToken, _bought);

        // Assert
        Assert.True((await GetOperationsAsync(api, cancellationToken)).Single().IsTrade);
    }

    /*
     * Этот тест проверяет, что вывод с брокерского счёта стал переводом, если на другом счёте есть такое же поступление того же дня.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("70", new[] { OperationKind.Transfer })]
    [InlineData("71", new[] { OperationKind.Expense, OperationKind.Income })]
    public async Task Import_LinksWithdrawal_ToSameIncome(string received, OperationKind[] expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow income = _coupon with { Account = StatementFile.ACCOUNT, Description = "Вход. перевод", Amount = received };

        // Act
        await ImportAsync(api, cancellationToken, income, _withdrawn);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Select(operation => operation.Kind).Order());
    }

    // Счета создаются при первой загрузке с нулевым остатком.
    private static async Task<ImportResult> ImportAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(rows),
            Today = _today,
            Accounts = rows
                .Select(row => row.Account!)
                .Distinct()
                .Select(number => CreateAccount(number, accounts.FirstOrDefault(account => account.BankAccountDigits == number[^4..])?.Id))
                .ToArray(),
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ImportResult>(cancellationToken))!;
    }

    private static ImportAccountRequest CreateAccount(string number, Guid? accountId)
    {
        return new ImportAccountRequest()
        {
            Number = number,
            AccountId = accountId,
            Name = accountId is null ? number : null,
            Balance = accountId is null ? 0m : null,
            Settings = accountId is null && number != StatementFile.ACCOUNT
                ? new SaveBrokerageAccountRequest() { Name = "Брокерский" }
                : null,
        };
    }

    private static Task<OperationDetails[]> GetOperationsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<OperationDetails[]>("/api/operations?from=2024-01-02&to=2099-12-31", cancellationToken);
    }

    private static Task<AccountDetails[]> GetAccountsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<AccountDetails[]>("/api/accounts?on=2099-12-31", cancellationToken);
    }
}
