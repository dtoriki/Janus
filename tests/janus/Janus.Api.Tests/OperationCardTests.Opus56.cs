/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы OperationCardReader и StatementRows через API бюджета: всё, что известно об операции.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Данные строки банка видны в карточке, а после повторной загрузки обновляются.
 * 2. Погашение собрано из трёх строк банка.
 * 3. У операций, загруженных до появления строк, данные банка появляются после повторной загрузки.
 * 4. Остатки до и после операции учитывают порядок операций одного дня.
 * 5. Кредитные счета предлагаются только расходу, который может оказаться погашением.
 * 6. Чужая операция недоступна, а вместе с операцией удаляются её строки.
 * 7. Кредитный счёт, указанный для договора, применяется при следующих загрузках, а последний выбор заменяет прежний.
 */

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class OperationCardTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string THIRD_ACCOUNT = "40817810000000009012";

    private static readonly DateOnly _today = new(DateTime.UtcNow.Year + 1, 12, 27);

    private static readonly StatementRow _paid = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Перевод для погаш. задолж. Дог. ABC0000001 от 010224",
        Amount = "500",
    };

    private static readonly StatementRow _received = _paid with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    private static readonly StatementRow _record = _paid with { Account = StatementFile.OTHER_ACCOUNT, Description = "Погашение ОД Дог. ABC0000001 от 010224" };

    /*
     * Этот тест проверяет, что данные банка попали в карточку целиком.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsStatementRow()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, new StatementRow() { PostedDate = "22.12.2026", Comment = "к ужину", Cashback = "5" });

        // Act
        OperationCard card = await GetSingleCardAsync(api, cancellationToken);

        // Assert
        Assert.Equal(
            new StatementRecord(card.Operation.AccountId, OperationKind.Expense, new DateOnly(2026, 12, 20), 100m)
            {
                IsComplete = true,
                PostedOn = new DateOnly(2026, 12, 22),
                AccountName = StatementFile.ACCOUNT_NAME,
                AccountNumber = StatementFile.ACCOUNT,
                Currency = "RUR",
                CardName = "Карта",
                CardNumber = "220000******0000",
                Status = "Выполнен",
                Category = "Продукты",
                Mcc = "5411",
                Cashback = 5m,
                CashbackUnit = "Рубли",
                Comment = "к ужину",
                Description = @"GOROD\MAGAZIN",
            },
            card.Records.Single());
    }

    /*
     * Этот тест проверяет, что в карточке погашения видны все три строки банка: списание, поступление и запись о погашении.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsAllRows_OfRepayment()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record);

        // Act
        OperationCard card = await GetSingleCardAsync(api, cancellationToken);

        // Assert
        Assert.Equal(
            [(StatementFile.ACCOUNT, OperationKind.Expense), (StatementFile.OTHER_ACCOUNT, OperationKind.Income), (StatementFile.OTHER_ACCOUNT, OperationKind.Expense)],
            card.Records.Select(record => (record.AccountNumber, record.Kind)));
    }

    /*
     * Этот тест проверяет, что у операции без сохранённой строки известны её вид, день и сумма, а повторная загрузка добавляет остальное.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Import_CompletesOldOperation(bool isImportedAgain)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, new StatementRow());
        await api.ExecuteAsync(services => services.GetRequiredService<JanusBudgetContext>().StatementRows.ExecuteDeleteAsync(cancellationToken));

        // Act
        if (isImportedAgain)
        {
            await ImportAsync(api, cancellationToken, new StatementRow());
        }

        // Assert
        StatementRecord record = (await GetSingleCardAsync(api, cancellationToken)).Records.Single();
        Assert.Equal((100m, isImportedAgain, isImportedAgain ? @"GOROD\MAGAZIN" : null), (record.Amount, record.IsComplete, record.Description));
    }

    /*
     * Этот тест проверяет, что строка проведённой операции заменила строку операции в обработке.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_ReplacesPendingRow()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, new StatementRow() { Status = "В обработке", Description = "MAGAZIN" });

        // Act
        await ImportAsync(api, cancellationToken, new StatementRow());

        // Assert
        string?[] statuses = await api.ExecuteAsync(
            services => services.GetRequiredService<JanusBudgetContext>().StatementRows.Select(row => row.Status).ToArrayAsync(cancellationToken));
        Assert.Equal(["Выполнен"], statuses);
    }

    /*
     * Этот тест проверяет остатки до и после каждой операции одного дня. Выписка начинается с поздних операций.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(300, 1000, 700)]
    [InlineData(200, 1200, 1000)]
    [InlineData(50, 1250, 1200)]
    public async Task Get_ReturnsBalances_InDayOrder(int amount, int expectedBefore, int expectedAfter)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow row = new();
        await ImportAsync(
            api, 700m, cancellationToken, row with { Amount = "300" }, row with { Amount = "200" }, row with { Amount = "50", Date = "19.12.2026" });

        // Act
        OperationCard card = await GetCardAsync(api, operation => operation.Amount == amount, cancellationToken);

        // Assert
        Assert.Equal(new BalanceStep(expectedBefore, expectedAfter), card.Balance);
    }

    /*
     * Этот тест проверяет остаток счёта, на который сделан перевод.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsTargetBalance_OfTransfer()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid sourceId = await api.CreateAccountAsync("Карта", 1000m, cancellationToken);
        Guid targetId = await api.CreateAccountAsync("Вклад", 50m, cancellationToken);
        SaveOperationRequest request = new() { Kind = OperationKind.Transfer, Date = _today, Amount = 100m, AccountId = sourceId, TargetAccountId = targetId };
        await api.CreateOperationAsync(request, cancellationToken);

        // Act
        OperationCard card = await GetSingleCardAsync(api, cancellationToken);

        // Assert
        Assert.Equal((new BalanceStep(1000m, 900m), new BalanceStep(50m, 150m)), (card.Balance, card.TargetBalance));
    }

    /*
     * Этот тест проверяет, что расходу предложены все кредитные счета, на которые в этот день пришла та же сумма.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsCandidates_WithSameAmountAndDay()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow other = _received with { Account = THIRD_ACCOUNT, Description = "Поступление" };
        await ImportAsync(api, cancellationToken, _paid, _received, other);

        // Act
        OperationCard card = await GetCardAsync(api, operation => operation.Kind == OperationKind.Expense, cancellationToken);

        // Assert
        Assert.Equal(["ABC0000001", null], card.Candidates.Select(candidate => candidate.ContractNumber).OrderDescending());
    }

    /*
     * Этот тест проверяет, что покупке и расходу, для которого подходящего поступления нет, кредитные счета не предлагаются.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("5411.0", "500", "20.12.2026")]
    [InlineData(null, "501", "20.12.2026")]
    [InlineData(null, "500", "21.12.2026")]
    public async Task Get_ReturnsNoCandidates_ForOtherExpenses(string? mcc, string receivedAmount, string receivedDate)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid with { Mcc = mcc }, _received with { Amount = receivedAmount, Date = receivedDate });

        // Act
        OperationCard card = await GetCardAsync(api, operation => operation.Kind == OperationKind.Expense, cancellationToken);

        // Assert
        Assert.Empty(card.Candidates);
    }

    /*
     * Этот тест проверяет, что чужая операция для пользователя не существует.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Get_ReturnsNotFound_ForOtherUser()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid otherUserId = Guid.NewGuid();
        Guid accountId = await api.CreateAccountAsync("Карта", 0m, cancellationToken, otherUserId);
        SaveOperationRequest request = new() { Kind = OperationKind.Expense, Date = _today, Amount = 1m, AccountId = accountId };
        Guid id = await api.CreateOperationAsync(request, cancellationToken, otherUserId);

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Get, $"/api/operations/{id}", cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что вместе с погашением удалены все строки банка, из которых оно собрано.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Delete_RemovesRows()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record);
        Guid id = (await GetOperationsAsync(api, cancellationToken)).Single().Id;

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Delete, $"/api/operations/{id}", cancellationToken);

        // Assert
        Assert.Equal(0, await api.ExecuteAsync(services => services.GetRequiredService<JanusBudgetContext>().StatementRows.CountAsync(cancellationToken)));
    }

    /*
     * Этот тест проверяет, что после первого указания списание по тому же договору из новой выписки сразу стало погашением той же карты,
     * хотя поступления на неё в выписке нет, а запись о нём присоединена. Без указания импорт ничего не решает.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public async Task Import_AppliesRememberedContract(bool isMarked, int expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _record);
        if (isMarked)
        {
            await RepayAsync(api, _record, cancellationToken);
        }

        // Act
        StatementRow[] rows = new[] { _paid, _record }.Select(row => row with { Date = "25.12.2026", Amount = "700" }).ToArray();
        await ImportAsync(api, cancellationToken, rows);

        // Assert
        Assert.Equal(expected, (await GetOperationsAsync(api, cancellationToken)).Count(operation => operation.Amount == 700m));
    }

    /*
     * Этот тест проверяет, что присоединённая при загрузке запись не считается новой операцией.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_CountsJoinedRecordAsKnown()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record);
        StatementRow[] rows = new[] { _paid, _received, _record }.Select(row => row with { Date = "25.12.2026", Amount = "700" }).ToArray();

        // Act
        ImportResult result = await ImportAsync(api, cancellationToken, rows);

        // Assert
        Assert.Equal((2, 1, 1), (result.AddedCount, result.KnownCount, result.TransferCount));
    }

    /*
     * Этот тест проверяет, что погашение после дня создания счёта уменьшило долг один раз, хотя банк показал его тремя строками.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_ReducesDebtOnce_ByLaterRepayment()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, -1000m, cancellationToken, _paid, _received, _record);
        string date = _today.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

        // Act
        await ImportAsync(api, cancellationToken, new[] { _paid, _received, _record }.Select(row => row with { Date = date, Amount = "700" }).ToArray());

        // Assert
        Assert.Equal(-300m, (await GetAccountsAsync(api, cancellationToken)).OfType<CreditAccountDetails>().Single().Balance);
    }

    /*
     * Этот тест проверяет, что другая запись с тем же договором, например о процентах, осталась расходом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsOtherRecords_OfContract()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received, _record);

        // Act
        await ImportAsync(
            api,
            cancellationToken,
            _paid with { Date = "25.12.2026" },
            _received with { Date = "25.12.2026" },
            _record with { Date = "25.12.2026", Amount = "100", Description = "Проценты Дог. ABC0000001 от 010224" });

        // Assert
        Assert.Contains(await GetOperationsAsync(api, cancellationToken), operation => operation is { Kind: OperationKind.Expense, Amount: 100m });
    }

    /*
     * Этот тест проверяет, что для договора действует последний выбор пользователя.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ReplacesRememberedCard()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _paid, _received with { Amount = "1" }, _received with { Account = THIRD_ACCOUNT, Amount = "2" });
        await RepayAsync(api, _paid, cancellationToken);

        // Act
        await RepayAsync(api, _paid, cancellationToken, THIRD_ACCOUNT);

        // Assert
        OperationCard card = await GetCardAsync(api, operation => operation.Amount == 500m, cancellationToken);
        Assert.Equal(await FindIdAsync(api, THIRD_ACCOUNT, cancellationToken), card.ContractAccountId);
    }

    // Называет операцию из этой строки погашением кредитного счёта.
    private static async Task RepayAsync(ApiFixture api, StatementRow row, CancellationToken cancellationToken, string card = StatementFile.OTHER_ACCOUNT)
    {
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Title == row.Description && operation.Kind != OperationKind.Income);
        SaveOperationRequest request = new()
        {
            Kind = OperationKind.Transfer,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = await FindIdAsync(api, StatementFile.ACCOUNT, cancellationToken),
            TargetAccountId = await FindIdAsync(api, card, cancellationToken),
            Title = operation.Title,
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    private static Task<ImportResult> ImportAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        return ImportAsync(api, 0m, cancellationToken, rows);
    }

    // Счета создаются при первой загрузке: первый обычный, остальные кредитные.
    private static async Task<ImportResult> ImportAsync(ApiFixture api, decimal balance, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(rows),
            Today = _today,
            Accounts = rows
                .Select(row => row.Account!)
                .Distinct()
                .Select(number => CreateAccount(number, balance, accounts.FirstOrDefault(account => account.BankAccountDigits == number[^4..])?.Id))
                .ToArray(),
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<ImportResult>(cancellationToken))!;
    }

    private static ImportAccountRequest CreateAccount(string number, decimal balance, Guid? accountId)
    {
        return new ImportAccountRequest()
        {
            Number = number,
            AccountId = accountId,
            Name = accountId is null ? number : null,
            Balance = accountId is null ? balance : null,
            Settings = accountId is null && number != StatementFile.ACCOUNT
                ? new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 1000m, Today = _today }
                : null,
        };
    }

    private static async Task<OperationCard> GetSingleCardAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return await GetCardAsync(api, _ => true, cancellationToken);
    }

    private static async Task<OperationCard> GetCardAsync(ApiFixture api, Func<OperationDetails, bool> isWanted, CancellationToken cancellationToken)
    {
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single(isWanted);

        return await api.GetAsync<OperationCard>($"/api/operations/{operation.Id}", cancellationToken);
    }

    private static async Task<Guid> FindIdAsync(ApiFixture api, string number, CancellationToken cancellationToken)
    {
        return (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == number[^4..]).Id;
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
