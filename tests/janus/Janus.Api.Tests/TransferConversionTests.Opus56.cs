/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется метод BudgetWriter.UpdateOperationAsync через API бюджета: расход или доход становится переводом.
 *
 * Тесты покрывают следующие аспекты:
 * 1. С признаком переводами становятся все операции счёта с тем же названием, без признака — одна.
 * 2. Встречная операция из выписки второго счёта входит в тот же перевод, а долг не меняется.
 * 3. Повторная загрузка обеих выписок ничего не добавляет.
 * 4. Доход становится переводом на свой счёт.
 * 5. Операции другого счёта и с другим названием в подсчёт не входят.
 * 6. Код торговой точки у перевода не остаётся.
 */

using System.Net.Http.Json;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class TransferConversionTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string TITLE = "Погашение ОД Дог. 1";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _payment = new()
    {
        Card = null,
        Mcc = null,
        Category = "Прочие расходы",
        Description = TITLE,
        Amount = "500",
    };

    private static readonly StatementRow _received = _payment with { Account = StatementFile.OTHER_ACCOUNT, Kind = "Пополнение", Category = "Пополнения" };

    /*
     * Этот тест проверяет, сколько операций стало переводами. Каждая пара встречных операций превращается в одну.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(true, 2, 0)]
    [InlineData(false, 1, 2)]
    public async Task Update_ConvertsSameTitle(bool isForAll, int transfers, int others)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment, _payment with { Amount = "700" }, _received, _received with { Amount = "700" });

        // Act
        await ConvertAsync(api, OperationKind.Expense, isForAll, cancellationToken);

        // Assert
        OperationDetails[] operations = await GetOperationsAsync(api, cancellationToken);
        int count = operations.Count(operation => operation.Kind == OperationKind.Transfer);
        Assert.Equal((transfers, others), (count, operations.Length - count));
    }

    /*
     * Этот тест проверяет, что долг и остаток после смены вида прежние, даже если встречной операции в выписке нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("500")]
    [InlineData("501")]
    public async Task Update_KeepsBalances(string receivedAmount)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment, _received with { Amount = receivedAmount });
        AccountDetails[] before = await GetAccountsAsync(api, cancellationToken);

        // Act
        await ConvertAsync(api, OperationKind.Expense, isForAll: true, cancellationToken);

        // Assert
        AccountDetails[] after = await GetAccountsAsync(api, cancellationToken);
        Assert.Equal(before.Select(account => account.Balance), after.Select(account => account.Balance));
    }

    /*
     * Этот тест проверяет, что повторная загрузка узнаёт обе стороны перевода.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(OperationKind.Expense)]
    [InlineData(OperationKind.Income)]
    public async Task Import_AddsNothing_AfterConversion(OperationKind kind)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment, _received);
        await ConvertAsync(api, kind, isForAll: true, cancellationToken);

        // Act
        ImportResult result = await ImportAsync(api, cancellationToken, _payment, _received);

        // Assert
        Assert.Equal(new ImportResult(0, 2, 0), result);
    }

    /*
     * Этот тест проверяет, что доход стал переводом на свой счёт, а не с него.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ConvertsIncome_ToItsAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment with { Description = "Покупка" }, _received);
        Guid creditId = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == "5678").Id;

        // Act
        await ConvertAsync(api, OperationKind.Income, isForAll: false, cancellationToken);

        // Assert
        Assert.Equal(creditId, (await GetOperationsAsync(api, cancellationToken)).Single().TargetAccountId);
    }

    /*
     * Этот тест проверяет, что покупка с кодом торговой точки тоже становится переводом.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Update_ClearsMcc_OfOthers()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment, _payment with { Mcc = "6012.0" }, _received with { Description = "Проценты", Amount = "1" });

        // Act
        await ConvertAsync(api, OperationKind.Expense, isForAll: true, cancellationToken);

        // Assert
        Assert.Equal(2, (await GetOperationsAsync(api, cancellationToken)).Count(operation => operation is { Kind: OperationKind.Transfer, Mcc: null }));
    }

    /*
     * Этот тест проверяет, что для одного счёта считаются только его операции с этим названием.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetSameTitleCounts_CountsOperationsOfAccount()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _payment, _payment, _payment with { Description = "Магазин" }, _received with { Kind = "Списание" });
        Guid accountId = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == "1234").Id;

        // Act
        SameTitleCount[] counts = await api.GetAsync<SameTitleCount[]>(
            $"/api/operations/same-title?kind=Expense&title={Uri.EscapeDataString(TITLE)}&accountId={accountId}", cancellationToken);

        // Assert
        Assert.Equal([new SameTitleCount(null, 2)], counts);
    }

    // Делает переводом между двумя счетами первую операцию этого вида с нужным названием.
    private static async Task ConvertAsync(ApiFixture api, OperationKind kind, bool isForAll, CancellationToken cancellationToken)
    {
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).First(item => item.Kind == kind && item.Title == TITLE);
        Guid otherId = (await GetAccountsAsync(api, cancellationToken)).Single(account => account.Id != operation.AccountId).Id;
        SaveOperationRequest request = new()
        {
            Kind = OperationKind.Transfer,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = kind == OperationKind.Expense ? operation.AccountId : otherId,
            TargetAccountId = kind == OperationKind.Expense ? otherId : operation.AccountId,
            Title = operation.Title,
            ApplyTransferToSameTitle = isForAll,
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    // Счета создаются при первой загрузке, дальше операции попадают на них же.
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
        };
    }

    private static Task<OperationDetails[]> GetOperationsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<OperationDetails[]>("/api/operations?from=2026-12-01&to=2026-12-31", cancellationToken);
    }

    private static Task<AccountDetails[]> GetAccountsAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken);
    }
}
