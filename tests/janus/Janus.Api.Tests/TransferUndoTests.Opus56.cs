/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы BudgetWriter и OperationSides через API бюджета: пользователь отменяет или меняет перевод и погашение.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Перевод, который перестал быть переводом, снова становится двумя операциями, а повторные загрузки ничего не добавляют.
 * 2. Остаток второго счёта возвращается после отмены, удаления, смены счёта, суммы и дня.
 * 3. Правка названия остатки не меняет.
 * 4. Перевод на другой счёт отдаёт строку прежнего счёта обратно.
 * 5. Отмена и удаление погашения возвращают записи банка и долг.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class TransferUndoTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string SAVINGS = "Накопления";
    private const string RECORD_TITLE = "Погашение ОД Дог. 1";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _sent = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = "Между своими счетами",
        Amount = "500",
    };

    private static readonly StatementRow _received = _sent with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    private static readonly StatementRow _record = _sent with { Account = StatementFile.OTHER_ACCOUNT, Description = RECORD_TITLE };

    /*
     * Этот тест проверяет, что выписка загружается любое число раз после того, как перевод стал расходом или доходом.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense)]
    [InlineData(OperationKind.Income)]
    public async Task Import_AddsNothing_AfterTransferIsUndone(OperationKind kind)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _sent, _received);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single();
        await UpdateAsync(api, transfer, Undo(transfer, kind), cancellationToken);

        // Act
        ImportResult[] results =
        [
            await ImportAsync(api, cancellationToken, _sent, _received),
            await ImportAsync(api, cancellationToken, _sent, _received),
            await ImportAsync(api, cancellationToken, _sent, _received),
        ];

        // Assert
        Assert.All(results, result => Assert.Equal(new ImportResult(0, 2, 0), result));
    }

    /*
     * Этот тест проверяет, что вторая сторона отменённого перевода возвращается отдельной операцией на свой счёт.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense)]
    [InlineData(OperationKind.Income)]
    public async Task Update_ReturnsOtherSide(OperationKind kind)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _sent, _received);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single();

        // Act
        await UpdateAsync(api, transfer, Undo(transfer, kind), cancellationToken);

        // Assert
        (OperationKind, Guid, decimal, string?)[] expected =
        [
            (OperationKind.Income, transfer.TargetAccountId!.Value, 500m, transfer.Title),
            (OperationKind.Expense, transfer.AccountId, 500m, transfer.Title),
        ];
        Assert.Equal(
            expected.OrderBy(operation => operation.Item1),
            (await GetOperationsAsync(api, cancellationToken))
                .Select(operation => (operation.Kind, operation.AccountId, operation.Amount, operation.Title))
                .OrderBy(operation => operation.Kind));
    }

    /*
     * Этот тест проверяет, что остатки обоих счетов не меняются, когда перевод отменяют и когда его возвращают.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Update_KeepsBalances_WhenBothSidesAreLoaded(bool isRestored)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _sent, _received);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single();
        decimal[] before = await GetBalancesAsync(api, cancellationToken);

        // Act
        await UpdateAsync(api, transfer, Undo(transfer, OperationKind.Expense), cancellationToken);
        if (isRestored)
        {
            await UpdateAsync(api, transfer, CreateRequest(transfer), cancellationToken);
        }

        // Assert
        Assert.Equal(before, await GetBalancesAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет остаток «Накоплений» после каждого действия с переводом, выписка которого загружена только с одной стороны.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("transfer", 1000)]
    [InlineData("transfer,rename", 1000)]
    [InlineData("transfer,amount", 1000)]
    [InlineData("transfer,late", 1500)]
    [InlineData("transfer,late,early", 1000)]
    [InlineData("transfer,undo", 1000)]
    [InlineData("transfer,undo,transfer", 1000)]
    [InlineData("transfer,undo,transfer,delete", 1000)]
    [InlineData("transfer,cash", 1000)]
    [InlineData("transfer,reverse", 1000)]
    [InlineData("transfer,reverse,undo", 1000)]
    public async Task Update_KeepsSavingsBalance(string steps, int expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid savingsId = await api.CreateAccountAsync(SAVINGS, 1000, cancellationToken);
        Guid cashId = await api.CreateAccountAsync("Наличные", 700, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent);
        Guid accountId = (await GetOperationsAsync(api, cancellationToken)).Single().AccountId;

        // Act
        foreach (string step in steps.Split(','))
        {
            OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
            SaveOperationRequest request = CreateRequest(operation);
            await UpdateAsync(
                api,
                operation,
                step switch
                {
                    "transfer" => request with { Kind = OperationKind.Transfer, AccountId = accountId, TargetAccountId = savingsId },
                    "rename" => request with { Title = "Отложить" },
                    "amount" => request with { Amount = 600 },
                    "late" => request with { Date = new DateOnly(2027, 12, 1) },
                    "early" => request with { Date = new DateOnly(2026, 12, 20) },
                    "undo" => request with { Kind = OperationKind.Expense, AccountId = accountId, TargetAccountId = null },
                    "cash" => request with { TargetAccountId = cashId },
                    "reverse" => request with { AccountId = savingsId, TargetAccountId = accountId },
                    _ => null,
                },
                cancellationToken);
        }

        // Assert
        AccountDetails[] accounts = await api.GetAsync<AccountDetails[]>("/api/accounts?on=2027-12-27", cancellationToken);
        Assert.Equal(expected, accounts.Single(account => account.Id == savingsId).Balance);
    }

    /*
     * Этот тест проверяет, что новый второй счёт тоже сохраняет остаток, с которым его создали.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_KeepsBalance_OfNewTarget()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid savingsId = await api.CreateAccountAsync(SAVINGS, 1000, cancellationToken);
        Guid cashId = await api.CreateAccountAsync("Наличные", 700, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent);
        OperationDetails expense = (await GetOperationsAsync(api, cancellationToken)).Single();
        SaveOperationRequest request = CreateRequest(expense) with { Kind = OperationKind.Transfer, TargetAccountId = savingsId };
        await UpdateAsync(api, expense, request, cancellationToken);

        // Act
        await UpdateAsync(api, expense, request with { TargetAccountId = cashId }, cancellationToken);

        // Assert
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        Assert.Equal(700, accounts.Single(account => account.Id == cashId).Balance);
    }

    /*
     * Этот тест проверяет, что перевод, введённый вручную и найденный в выписке, меняет остаток на всю сумму и после правки названия.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_KeepsBalance_OfManualTransfer()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid savingsId = await api.CreateAccountAsync(SAVINGS, 1000, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent with { Description = "Кафе", Amount = "70" });
        Guid accountId = (await GetOperationsAsync(api, cancellationToken)).Single().AccountId;
        SaveOperationRequest request = new()
        {
            Kind = OperationKind.Transfer,
            Date = new DateOnly(2026, 12, 20),
            Amount = 500,
            AccountId = accountId,
            TargetAccountId = savingsId,
        };
        Guid id = await api.CreateOperationAsync(request, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Id == id);

        // Act
        await UpdateAsync(api, transfer, request with { Title = "Отложить" }, cancellationToken);

        // Assert
        AccountDetails[] accounts = await GetAccountsAsync(api, cancellationToken);
        Assert.Equal(1500, accounts.Single(account => account.Id == savingsId).Balance);
    }

    /*
     * Этот тест проверяет, что поступление из выписки возвращается на прежний счёт, когда перевод направляют на другой.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ReturnsIncome_WhenTargetIsChanged()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid cashId = await api.CreateAccountAsync("Наличные", 700, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent, _received);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single();

        // Act
        await UpdateAsync(api, transfer, CreateRequest(transfer) with { TargetAccountId = cashId }, cancellationToken);

        // Assert
        Assert.Equal(
            transfer.TargetAccountId,
            (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Income).AccountId);
    }

    /*
     * Этот тест проверяет, что отмена погашения возвращает все три операции и прежние остатки, в том числе после ещё одной загрузки.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Update_ReturnsRepaymentRecord(bool isImported)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        OperationDetails repayment = await RepayAsync(api, cancellationToken, _sent, _received, _record);
        decimal[] before = await GetBalancesAsync(api, cancellationToken);

        // Act
        await UpdateAsync(api, repayment, Undo(repayment, OperationKind.Expense), cancellationToken);
        if (isImported)
        {
            await ImportAsync(api, cancellationToken, _sent, _received, _record);
        }

        // Assert
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        Assert.Equal((3, string.Join(' ', before)), (operations.Length, string.Join(' ', await GetBalancesAsync(api, cancellationToken))));
    }

    /*
     * Этот тест проверяет, что запись, которая сама стала погашением, после отмены снова расход с прежними остатками обоих счетов.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Update_RestoresBalances_WhenRecordWasRepayment(int count)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow other = _sent with { Description = "Кафе", Amount = "70" };
        await ImportAsync(api, cancellationToken, other, _record);
        decimal[] before = await GetBalancesAsync(api, cancellationToken);

        // Act
        for (int i = 0; i < count; i++)
        {
            OperationDetails repayment = await RepayAsync(api, cancellationToken, other, _record);
            await UpdateAsync(api, repayment, CreateRequest(repayment) with { Kind = OperationKind.Expense, AccountId = repayment.TargetAccountId!.Value, TargetAccountId = null }, cancellationToken);
        }

        // Assert
        Assert.Equal(before, await GetBalancesAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет, что удалённое погашение возвращается повторной загрузкой с прежними остатками.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_RestoresBalances_AfterRepaymentIsDeleted()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        OperationDetails repayment = await RepayAsync(api, cancellationToken, _sent, _received, _record);
        decimal[] before = await GetBalancesAsync(api, cancellationToken);
        await UpdateAsync(api, repayment, null, cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _sent, _received, _record);

        // Assert
        Assert.Equal(before, await GetBalancesAsync(api, cancellationToken));
    }

    // Загружает выписку, если её ещё нет. Если импорт сам не нашёл погашение, запись кредитного счёта называет им пользователь.
    private static async Task<OperationDetails> RepayAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        if ((await GetAccountsAsync(api, cancellationToken)).Length == 0)
        {
            await ImportAsync(api, cancellationToken, rows);
        }

        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        if (operations.FirstOrDefault(operation => operation.Kind == OperationKind.Transfer) is { } repayment)
        {
            return repayment;
        }

        OperationDetails record = operations.Single(operation => operation.Title == RECORD_TITLE);
        SaveOperationRequest request = CreateRequest(record) with
        {
            Kind = OperationKind.Transfer,
            AccountId = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == "1234").Id,
            TargetAccountId = record.AccountId,
        };
        await UpdateAsync(api, record, request, cancellationToken);

        return (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Transfer);
    }

    private static SaveOperationRequest Undo(OperationDetails transfer, OperationKind kind)
    {
        return CreateRequest(transfer) with
        {
            Kind = kind,
            AccountId = kind == OperationKind.Expense ? transfer.AccountId : transfer.TargetAccountId!.Value,
            TargetAccountId = null,
        };
    }

    private static SaveOperationRequest CreateRequest(OperationDetails operation)
    {
        return new SaveOperationRequest()
        {
            Kind = operation.Kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = operation.AccountId,
            TargetAccountId = operation.TargetAccountId,
            Title = operation.Title,
        };
    }

    // Без запроса удаляет операцию.
    private static async Task UpdateAsync(ApiFixture api, OperationDetails operation, SaveOperationRequest? request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(
            request is null ? HttpMethod.Delete : HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    // Счета создаются при первой загрузке, второй — кредитным. Дальше операции попадают на них же.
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
            Balance = accountId is null ? 2000m : null,
            Settings = accountId is null && number == StatementFile.OTHER_ACCOUNT ? new SaveCreditAccountRequest() { Name = number, Limit = 100000, Today = _today } : null,
        };
    }

    private static Task<OperationDetails[]> GetOperationsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<OperationDetails[]>("/api/operations?from=2026-12-01&to=2027-12-31", cancellationToken);
    }

    private static Task<AccountDetails[]> GetAccountsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
    }

    private static async Task<decimal[]> GetBalancesAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return (await GetAccountsAsync(api, cancellationToken)).OrderBy(account => account.Id).Select(account => account.Balance).ToArray();
    }
}
