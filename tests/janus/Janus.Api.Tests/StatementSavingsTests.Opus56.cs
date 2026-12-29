/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются накопительные счета API бюджета и их загрузка из выписки Альфа-Банка.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Накопительный счёт и способ начисления узнаются по выплате процентов, а не по названию счёта.
 * 2. Выплата процентов узнаётся по описанию вместе с месяцем и итоговой ставкой.
 * 3. Счёт создаётся при загрузке, проценты остаются доходом.
 * 4. Последняя выплата, сумма выплат, ставка и ожидаемые проценты.
 * 5. Неверные условия отклоняются, верные сохраняются и удаляются при смене вида.
 * 6. Способ начисления у созданного счёта не меняется.
 */

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Janus.Api.Statements;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class StatementSavingsTests
{
    private const string URI = "/api/statements/alfa-bank";
    private const string NAME = "Мой счёт";

    private static readonly DateOnly _today = new(2026, 12, 27);

    private static readonly StatementRow _deposit = new()
    {
        Date = "30.11.2026",
        AccountName = NAME,
        Description = "Между своими счетами",
        Amount = "36400",
        Kind = "Пополнение",
        Card = null,
        Mcc = null,
        Category = "Между своими счетами",
    };

    private static readonly StatementRow _interest = _deposit with
    {
        Description = "Выплата процентов на ежедневный остаток по счету за 11.2026 по итоговой ставке 10.00% годовых",
        Amount = "100",
        Category = "Накопления",
    };

    /*
     * Этот тест проверяет вид счёта и способ начисления процентов, узнанные по выплате. Название счёта на них не влияет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(NAME, "Выплата процентов на ежедневный остаток", AccountKinds.SAVINGS, InterestBasis.DailyBalance)]
    [InlineData(NAME, "Выплата процентов на минимальный остаток", AccountKinds.SAVINGS, InterestBasis.MonthlyMinimum)]
    [InlineData("Альфа-Счёт на минимальный остаток", "Выплата процентов на ежедневный остаток", AccountKinds.SAVINGS, InterestBasis.DailyBalance)]
    [InlineData(NAME, "Выплата процентов на средний остаток", AccountKinds.SAVINGS, null)]
    [InlineData("Альфа-Счёт на ежедневный остаток", "Между своими счетами", null, null)]
    public void Parse_FindsSavings_ByInterest(string name, string description, string? kind, InterestBasis? basis)
    {
        // Act
        BankStatement statement = AlfaBankStatement.Parse(
            StatementFile.Create(_deposit with { AccountName = name }, _interest with { AccountName = name, Description = description }));

        // Assert
        BankAccount account = statement.Accounts[StatementFile.ACCOUNT];
        Assert.Equal((kind, basis), (account.Kind, (account.Settings as SaveSavingsAccountRequest)?.Basis));
    }

    /*
     * Этот тест проверяет месяц и итоговую ставку из описания выплаты. Другие операции выплатой не считаются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Выплата процентов на ежедневный остаток по счету за 03.2027 по итоговой ставке 8.75% годовых", "2027-03 8.75")]
    [InlineData("Выплата процентов на минимальный остаток по счету за 01.2027 по итоговой ставке 9% годовых", "2027-01 9")]
    [InlineData("Выплата процентов на минимальный остаток", " ")]
    [InlineData("Списание процентов по кредиту за 11.2026", null)]
    [InlineData("Между своими счетами", null)]
    [InlineData(null, null)]
    public void FindInterest_ReturnsMonthAndRate(string? description, string? expected)
    {
        // Act
        BankInterest? interest = AlfaBankStatement.FindInterest(description);

        // Assert
        Assert.Equal(expected, interest is null ? null : FormattableString.Invariant($"{interest.Value.Month:yyyy-MM} {interest.Value.Rate}"));
    }

    /*
     * Этот тест проверяет, что вид и способ начисления видны до загрузки.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Preview_ReturnsSavings()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        PreviewStatementRequest request = new() { File = StatementFile.Create(_deposit, _interest) };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, $"{URI}/preview", cancellationToken, request);

        // Assert
        StatementPreview preview = (await response.Content.ReadFromJsonAsync<StatementPreview>(cancellationToken))!;
        Assert.Equal((AccountKinds.SAVINGS, new SaveSavingsAccountRequest()), (preview.Accounts.Single().Kind, preview.Accounts.Single().Settings));
    }

    /*
     * Этот тест проверяет данные загруженного счёта: последнюю выплату, её ставку и проценты, которые ожидаются за декабрь.
     * На счёте 36 500 рублей с 30 ноября, по ставке 10 % это 10 рублей в день.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_ReturnsInterest()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, new SaveSavingsAccountRequest(), cancellationToken, _interest, _deposit);

        // Assert
        SavingsAccountDetails account = await GetSavingsAsync(api, "2026-12-27", cancellationToken);
        SavingsAccountDetails expected = new(account.Id, "Альфа", 0m, 36500m, Bank.AlfaBank, "1234")
        {
            LastPayment = new InterestPayment(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), 100m, 10m),
            InterestTotal = 100m,
            CurrentRate = 10m,
            ExpectedInterest = 310m,
        };
        Assert.Equal(expected, account);
    }

    /*
     * Этот тест проверяет, что после выплаты за этот месяц проценты больше не ожидаются.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAccounts_ReturnsNoExpectedInterest_WhenPaid()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, new SaveSavingsAccountRequest(), cancellationToken, _interest, _deposit);

        // Act
        SavingsAccountDetails account = await GetSavingsAsync(api, "2026-11-30", cancellationToken);

        // Assert
        Assert.Null(account.ExpectedInterest);
    }

    /*
     * Этот тест проверяет, что проценты входят в доходы.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task Import_KeepsInterestAsIncome()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);

        // Act
        await ImportAsync(api, new SaveSavingsAccountRequest(), cancellationToken, _interest);

        // Assert
        OperationDetails[] operations = await api.GetAsync<OperationDetails[]>("/api/operations?from=2026-11-01&to=2026-12-31", cancellationToken);
        Assert.Equal((OperationKind.Income, 100m), (operations.Single().Kind, operations.Single().Amount));
    }

    /*
     * Этот тест проверяет, что указанная пользователем ставка заменяет ставку последней выплаты, а сверх предела действует базовая.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task GetAccounts_UsesOwnRate()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveSavingsAccountRequest settings = new() { Rate = 20m, RateLimit = 18250m, BaseRate = 10m };
        await ImportAsync(api, settings, cancellationToken, _interest, _deposit);

        // Act
        SavingsAccountDetails account = await GetSavingsAsync(api, "2026-12-27", cancellationToken);

        // Assert
        Assert.Equal((20m, 465m), (account.CurrentRate, account.ExpectedInterest));
    }

    /*
     * Этот тест проверяет, что условия, по которым проценты не посчитать, отклоняются.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(null, null, null, HttpStatusCode.OK)]
    [InlineData("8.75", null, null, HttpStatusCode.OK)]
    [InlineData("15", "1000000", "7", HttpStatusCode.OK)]
    [InlineData("0", null, null, HttpStatusCode.BadRequest)]
    [InlineData("-1", null, null, HttpStatusCode.BadRequest)]
    [InlineData("100.01", null, null, HttpStatusCode.BadRequest)]
    [InlineData("8.755", null, null, HttpStatusCode.BadRequest)]
    [InlineData("15", "1000000", null, HttpStatusCode.BadRequest)]
    [InlineData("15", null, "7", HttpStatusCode.BadRequest)]
    [InlineData("15", "0", "7", HttpStatusCode.BadRequest)]
    [InlineData(null, "1000000", "7", HttpStatusCode.BadRequest)]
    public async Task CreateAccount_ValidatesTerms(string? rate, string? limit, string? baseRate, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        SaveSavingsAccountRequest request = new() { Name = "Копилка", Rate = Parse(rate), RateLimit = Parse(limit), BaseRate = Parse(baseRate) };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, "/api/accounts", cancellationToken, Serialize(request));

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    /*
     * Этот тест проверяет, что накопительный счёт можно сделать обычным.
     */
    [Fact(Timeout = TestTimeouts.DATABASE)]
    public async Task UpdateAccount_RemovesTerms_WhenKindChanges()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, new SaveSavingsAccountRequest(), cancellationToken, _deposit);
        Guid id = (await GetSavingsAsync(api, "2026-12-27", cancellationToken)).Id;

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(
            HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, Serialize(new SaveAccountRequest() { Name = "Счёт" }));

        // Assert
        AccountDetails account = (await api.GetAsync<AccountDetails[]>("/api/accounts?on=2026-12-27", cancellationToken)).Single();
        Assert.IsType<AccountDetails>(account);
    }

    /*
     * Этот тест проверяет, что ставку созданного счёта изменить можно, а способ начисления нельзя.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData(InterestBasis.DailyBalance, HttpStatusCode.NoContent)]
    [InlineData(InterestBasis.MonthlyMinimum, HttpStatusCode.BadRequest)]
    public async Task UpdateAccount_KeepsBasis(InterestBasis basis, HttpStatusCode expected)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using ApiFixture api = await ApiFixture.StartAsync(cancellationToken);
        await ImportAsync(api, new SaveSavingsAccountRequest(), cancellationToken, _deposit);
        Guid id = (await GetSavingsAsync(api, "2026-12-27", cancellationToken)).Id;
        SaveSavingsAccountRequest request = new() { Name = "Альфа", Basis = basis, Rate = 12m };

        // Act
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Put, $"/api/accounts/{id}", cancellationToken, Serialize(request));

        // Assert
        Assert.Equal(expected, response.StatusCode);
    }

    private static async Task ImportAsync(ApiFixture api, SaveSavingsAccountRequest settings, CancellationToken cancellationToken, params StatementRow[] rows)
    {
        ImportStatementRequest request = new()
        {
            File = StatementFile.Create(rows),
            Today = _today,
            Accounts = [new ImportAccountRequest() { Number = StatementFile.ACCOUNT, Name = "Альфа", Settings = settings with { Name = "Альфа" } }],
        };
        using HttpResponseMessage response = await api.SendAsUserAsync(HttpMethod.Post, URI, cancellationToken, request);
        response.EnsureSuccessStatusCode();
    }

    private static async Task<SavingsAccountDetails> GetSavingsAsync(ApiFixture api, string on, CancellationToken cancellationToken)
    {
        return (SavingsAccountDetails)(await api.GetAsync<AccountDetails[]>($"/api/accounts?on={on}", cancellationToken)).Single();
    }

    // Вид счёта записывается, только если тип запроса при сериализации — общий.
    private static JsonElement Serialize(SaveAccountRequest request)
    {
        return JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web);
    }

    private static decimal? Parse(string? value)
    {
        return value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
    }
}
