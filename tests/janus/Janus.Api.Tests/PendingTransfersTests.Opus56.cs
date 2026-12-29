/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс StatementImporter через API бюджета: операции, которые банк сначала показал в обработке.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Операция в обработке, которую пользователь сделал переводом, остаётся одним переводом, когда банк её проводит с новым описанием.
 * 2. Выписка другого счёта такой перевод не удаляет, отмена в банке — тоже.
 * 3. Операция в обработке, изменённая пользователем, узнаётся по строке банка, и правка сохраняется.
 * 4. Проведённая операция, которую пользователь не менял, связывается со второй стороной перевода и с погашением.
 */

using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Janus.Api.Tests;

public partial class PendingTransfersTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string PENDING = "В обработке";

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

    private static readonly StatementRow _cafe = _sent with { Description = "Кафе", Amount = "70" };

    /*
     * Этот тест проверяет, что перевод из операции в обработке остаётся одним и после проведения, и после ещё одной загрузки.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Списание", 1)]
    [InlineData("Списание", 2)]
    [InlineData("Пополнение", 1)]
    [InlineData("Пополнение", 2)]
    public async Task Import_KeepsTransfer_WhenPosted(string kind, int count)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        Guid cashId = await api.CreateAccountAsync("Наличные", 1000, cancellationToken);
        StatementRow pending = _sent with { Kind = kind, Status = PENDING, Description = "Операция X" };
        await ImportAsync(api, cancellationToken, pending);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        await ConvertAsync(api, operation, cashId, cancellationToken);
        OperationDetails transfer = (await GetOperationsAsync(api, cancellationToken)).Single();

        // Act
        for (int i = 0; i < count; i++)
        {
            await ImportAsync(api, cancellationToken, pending with { Status = "Выполнен", Description = "Операция X проведена" });
        }

        // Assert
        Assert.Equal([transfer], await GetOperationsAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет, что перевод, который вручную сделан из поступления в обработке, не удаляет выписка счёта-источника
     * и выписка своего счёта, где этой операции уже нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(StatementFile.ACCOUNT)]
    [InlineData(StatementFile.OTHER_ACCOUNT)]
    public async Task Import_KeepsPendingTransfer(string number)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow otherCafe = _cafe with { Account = StatementFile.OTHER_ACCOUNT };
        await ImportAsync(api, cancellationToken, _cafe, otherCafe, _received with { Status = PENDING, Description = "Пополнение X" });
        OperationDetails income = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Income);
        await ConvertAsync(api, income, await FindIdAsync(api, StatementFile.ACCOUNT, cancellationToken), cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, number == StatementFile.ACCOUNT ? _cafe : otherCafe);

        // Assert
        Assert.Single(await GetOperationsAsync(api, cancellationToken), operation => operation.Kind == OperationKind.Transfer);
    }

    /*
     * Этот тест проверяет, что выписка счёта-источника не отмечает проведённым поступление, которое ещё в обработке:
     * иначе проведённая строка добавилась бы к переводу ещё раз.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsTransfer_WhenOtherSideIsPostedFirst()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow pending = _received with { Status = PENDING, Description = "Пополнение X" };
        await ImportAsync(api, cancellationToken, _cafe, pending);
        OperationDetails income = (await GetOperationsAsync(api, cancellationToken)).Single(operation => operation.Kind == OperationKind.Income);
        await ConvertAsync(api, income, await FindIdAsync(api, StatementFile.ACCOUNT, cancellationToken), cancellationToken);
        await ImportAsync(api, cancellationToken, _cafe, _sent);
        await ImportAsync(api, cancellationToken, _cafe, _sent);

        // Act
        await ImportAsync(api, cancellationToken, pending with { Status = "Выполнен", Description = "Пополнение X проведено" });

        // Assert
        Assert.Equal(2, (await GetOperationsAsync(api, cancellationToken)).Length);
    }

    /*
     * Этот тест проверяет, что правка операции в обработке сохраняется, когда банк проводит её с новым описанием.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsUserChanges_WhenPosted()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow pending = _sent with { Status = PENDING, Description = "Операция X" };
        await ImportAsync(api, cancellationToken, pending);
        OperationDetails operation = (await GetOperationsAsync(api, cancellationToken)).Single();
        await UpdateAsync(api, operation, CreateRequest(operation) with { Amount = 450, Title = "Ужин" }, cancellationToken);
        OperationDetails[] changed = await GetOperationsAsync(api, cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, pending with { Status = "Выполнен", Description = "Операция X проведена" });

        // Assert
        Assert.Equal(changed, await GetOperationsAsync(api, cancellationToken));
    }

    /*
     * Этот тест проверяет, что операция, которую провёл банк, не считается изменённой пользователем, сколько бы времени ни прошло,
     * и становится переводом, когда загружают второй счёт.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("Выполнен")]
    [InlineData(PENDING)]
    public async Task Import_LinksTransfer_WhichWasPending(string status)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, cancellationToken, _sent with { Status = status });
        await MakeOlderAsync(api, cancellationToken);
        await ImportAsync(api, cancellationToken, _sent);

        // Act
        await ImportAsync(api, cancellationToken, _received);

        // Assert
        Assert.Equal(OperationKind.Transfer, (await GetOperationsAsync(api, cancellationToken)).Single().Kind);
    }

    /*
     * Этот тест проверяет, что запись о погашении, которая была в обработке, присоединяется к погашению после проведения.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_JoinsRepaymentRecord_WhichWasPending()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        StatementRow record = _sent with { Account = StatementFile.OTHER_ACCOUNT, Description = "Погашение ОД Дог. 1" };
        await ImportAsync(api, cancellationToken, _sent, _received, record with { Status = PENDING });
        await MakeOlderAsync(api, cancellationToken);

        // Act
        await ImportAsync(api, cancellationToken, _sent, _received, record);

        // Assert
        Assert.Equal(OperationKind.Transfer, (await GetOperationsAsync(api, cancellationToken)).Single().Kind);
    }

    // Делает вид, что операции загружены час назад.
    private static Task<bool> MakeOlderAsync(ApiFixture api, CancellationToken cancellationToken)
    {
        return api.ExecuteAsync(async provider =>
        {
            await provider.GetRequiredService<JanusBudgetContext>().Operations
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(operation => operation.CreatedAtUtc, operation => operation.CreatedAtUtc.AddHours(-1))
                        .SetProperty(operation => operation.LastUpdatedAtUtc, operation => operation.LastUpdatedAtUtc.AddHours(-1)),
                    cancellationToken);

            return true;
        });
    }

    // Делает операцию переводом: расход уходит на второй счёт, доход приходит с него.
    private static Task ConvertAsync(ApiFixture api, OperationDetails operation, Guid otherId, CancellationToken cancellationToken)
    {
        bool isExpense = operation.Kind == OperationKind.Expense;
        SaveOperationRequest request = CreateRequest(operation) with
        {
            Kind = OperationKind.Transfer,
            AccountId = isExpense ? operation.AccountId : otherId,
            TargetAccountId = isExpense ? otherId : operation.AccountId,
        };

        return UpdateAsync(api, operation, request, cancellationToken);
    }

    private static SaveOperationRequest CreateRequest(OperationDetails operation)
    {
        return new SaveOperationRequest()
        {
            Kind = operation.Kind,
            Date = operation.Date,
            Amount = operation.Amount,
            AccountId = operation.AccountId,
            Title = operation.Title,
        };
    }

    private static async Task UpdateAsync(ApiFixture api, OperationDetails operation, SaveOperationRequest request, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/operations/{operation.Id}", cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    // Счета создаются при первой загрузке, второй — кредитным. Дальше операции попадают на них же.
    private static async Task ImportAsync(ApiFixture api, CancellationToken cancellationToken, params StatementRow[] rows)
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

    private static async Task<Guid> FindIdAsync(ApiFixture api, string number, CancellationToken cancellationToken)
    {
        return (await GetAccountsAsync(api, cancellationToken)).Single(account => account.BankAccountDigits == number[^4..]).Id;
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
