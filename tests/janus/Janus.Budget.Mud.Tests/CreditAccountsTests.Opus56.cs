/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы кредитных счетов: AccountTotals, AccountOperations, CreditRepayment, CreditAccountInput,
 * FlowLanes и подписи BudgetLabels.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Свои деньги и долг складываются отдельно.
 * 2. Операции глазами своих денег: переводы на кредитный счёт и с него, покупки в кредит.
 * 3. Сколько нужно вернуть до последнего дня без процентов с учётом плановых операций.
 * 4. Условия, которые уходят на сервер из формы, и проверка ввода.
 * 5. Подписи счёта, прогноза и напоминания на двух языках.
 * 6. Линии кредитных денег в «Потоке».
 * 7. Долг показан без знака минус.
 */

using System.Globalization;
using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud.Tests;

public partial class CreditAccountsTests
{
    private static readonly DateOnly _today = new(2026, 12, 28);
    private static readonly Guid _card = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _cash = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid _credit = Guid.Parse("33333333-3333-3333-3333-333333333333");

    /*
     * Этот тест проверяет, что лимит не считается деньгами, а долг не вычитается из своих.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void AccountTotals_SeparateOwnMoneyFromDebt()
    {
        // Arrange
        AccountDetails[] accounts = CreateAccounts(-300m, null);

        // Act
        (decimal Own, decimal Debt) totals = (AccountTotals.GetOwn(accounts), AccountTotals.GetCreditDebt(accounts));

        // Assert
        Assert.Equal((1500m, 300m), totals);
    }

    /*
     * Этот тест проверяет, что свои деньги на одном кредитном счёте входят в общий остаток, но не уменьшают долг на другом.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void AccountTotals_CountOwnMoneyOnCredit()
    {
        // Arrange
        AccountDetails[] accounts = [.. CreateAccounts(-300m, null), new CreditAccountDetails(Guid.NewGuid(), "Вторая", 0m, 200m) { Limit = 1000m }];

        // Act
        (decimal Own, decimal Debt) totals = (AccountTotals.GetOwn(accounts), AccountTotals.GetCreditDebt(accounts));

        // Assert
        Assert.Equal((1700m, 300m), totals);
    }

    /*
     * Этот тест проверяет вывод остатка: у кредитного счёта долг назван долгом, а не показан с минусом.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", -300, true, "долг 300 ₽")]
    [InlineData("en", -300, true, "300 ₽ owed")]
    [InlineData("ru", 200, true, "200 ₽")]
    [InlineData("ru", 0, true, "0 ₽")]
    [InlineData("ru", -300, false, "−300 ₽")]
    public void GetBalance_NamesDebt(string language, int balance, bool isCredit, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);

        // Act
        string text = BudgetLabels.GetBalance(localizer, JanusMask.Visible, balance, isCredit);

        // Assert
        Assert.Equal(expected, text.Replace('\u00a0', ' '));
    }

    /*
     * Этот тест проверяет линии кредитных денег: у прихода и ухода свои суммы и подписи, пустых линий нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 105, 30, true, "С кредиток 105")]
    [InlineData("ru", 105, 30, false, "Погашение кредиток 30")]
    [InlineData("en", 105, 30, true, "From credit cards 105")]
    [InlineData("en", 105, 30, false, "Credit card repayment 30")]
    [InlineData("ru", 105, 0, false, "")]
    public void CreateLanes_ReturnsCreditMoney(string language, int incoming, int outgoing, bool isIncoming, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        AccountKindFlow[] flows = [new(AccountKinds.CREDIT, incoming, outgoing)];

        // Act
        FlowLane[] lanes = FlowLanes.Create(flows, isIncoming);

        // Assert
        Assert.Equal(expected, string.Join(',', lanes.Select(lane =>
            string.Create(CultureInfo.InvariantCulture, $"{BudgetLabels.GetAccountKind(localizer, lane.AccountKind!, isIncoming)} {lane.Amount:0}"))));
    }

    /*
     * Этот тест проверяет, как операция суммой 100 меняет свои деньги: взятое в долг прибавляется, погашенное вычитается.
     * Покупка в кредит на графике не показана.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(OperationKind.Expense, 0, 0, "Expense 100")]
    [InlineData(OperationKind.Expense, 100, 0, "")]
    [InlineData(OperationKind.Expense, 70, 0, "Expense 30")]
    [InlineData(OperationKind.Income, 0, 100, "")]
    [InlineData(OperationKind.Income, 0, 70, "Income 30")]
    [InlineData(OperationKind.Transfer, 0, 100, "Expense 100")]
    [InlineData(OperationKind.Transfer, 0, 10, "Expense 10")]
    [InlineData(OperationKind.Transfer, 100, 0, "Income 100")]
    [InlineData(OperationKind.Transfer, 0, 0, "Transfer 100")]
    public void ProjectOwn_ReturnsOwnMoneyChanges(OperationKind kind, int borrowed, int repaid, string expected)
    {
        // Arrange
        OperationDetails operation = CreateOperation(kind, 0, 100m, _card, null) with { Borrowed = borrowed, Repaid = repaid };

        // Act
        OperationDetails[] operations = AccountOperations.ProjectOwn([operation]);

        // Assert
        Assert.Equal(expected, string.Join(',', operations.Select(projected =>
            string.Create(CultureInfo.InvariantCulture, $"{projected.Kind} {projected.Amount:0}"))));
    }

    /*
     * Этот тест проверяет долг к последнему дню без процентов: плановое погашение вычтено, плановая покупка прибавлена,
     * операции после этого дня не учтены. Далёкий день в напоминание не входит, прошедший входит.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(-300, 10, "", "300")]
    [InlineData(-300, 10, "5:100", "200")]
    [InlineData(-300, 10, "5:300", "")]
    [InlineData(-300, 10, "5:300 6:-40", "40")]
    [InlineData(-300, 10, "11:300", "300")]
    [InlineData(-300, 15, "", "")]
    [InlineData(-300, -3, "1:300", "300")]
    [InlineData(-300, null, "", "")]
    [InlineData(0, 10, "", "")]
    public void CreateRepayments_ReturnsRemainingDebt(int balance, int? dueIn, string planned, string expected)
    {
        // Arrange
        AccountDetails[] accounts = CreateAccounts(balance, dueIn is null ? null : _today.AddDays(dueIn.Value));
        OperationDetails[] operations = planned
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => text.Split(':').Select(int.Parse).ToArray())
            .Select(item => item[1] > 0
                ? CreateOperation(OperationKind.Transfer, item[0], item[1], _card, _credit)
                : CreateOperation(OperationKind.Expense, item[0], -item[1], _credit, null))
            .ToArray();

        // Act
        CreditRepayment[] repayments = CreditRepayment.Create(accounts, operations, _today, _today.AddDays(14));

        // Assert
        Assert.Equal(expected, string.Join(',', repayments.Select(repayment => repayment.Amount.ToString("0", CultureInfo.InvariantCulture))));
    }

    /*
     * Этот тест проверяет запрос из формы: общие данные добавляются к запросу вида, а сам вид доходит до сервера.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, "credit -300")]
    [InlineData(false, " 300")]
    public void CreateRequest_KeepsKindInJson(bool isCredit, string expected)
    {
        // Arrange
        AccountKindInput input = isCredit ? new CreditAccountInput() { Limit = 1000m } : new OrdinaryAccountInput();
        decimal balance = input.ConvertAmount(300m)!.Value;

        // Act
        SaveAccountRequest request = input.CreateRequest(balance, _today) with { Name = "Карта", OpeningBalance = balance };

        // Assert
        JsonElement json = JsonSerializer.SerializeToElement(request, JsonSerializerOptions.Web);
        string? kind = json.TryGetProperty(AccountKinds.DISCRIMINATOR, out JsonElement value) ? value.GetString() : null;
        Assert.Equal(expected, $"{kind} {json.GetProperty("openingBalance").GetDecimal():0}");
    }

    /*
     * Этот тест проверяет, что указанный вручную день сохраняется только вместе с долгом.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(-300, "2027-01-12")]
    [InlineData(0, null)]
    [InlineData(300, null)]
    public void CreateRequest_KeepsGraceEnd_OnlyWithDebt(int balance, string? expected)
    {
        // Arrange
        CreditAccountInput input = new() { Limit = 1000m, GraceEndsOn = new DateTime(2027, 1, 12) };

        // Act
        SaveCreditAccountRequest request = (SaveCreditAccountRequest)input.CreateRequest(balance, _today);

        // Assert
        Assert.Equal(expected, request.GraceEndsOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    /*
     * Этот тест проверяет, что вычисленный день не попадает в поле ручного ввода: иначе он сохранился бы как указанный.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void CreditInput_TakesOnlyManualGraceEnd(bool isManual, bool expected)
    {
        // Arrange
        CreditAccountDetails credit = new(_credit, "Кредитка", 0m, -300m) { Limit = 1000m, GraceEndsOn = _today, IsGraceEndManual = isManual };

        // Act
        CreditAccountInput input = new(credit);

        // Assert
        Assert.Equal(expected, input.GraceEndsOn is not null);
    }

    /*
     * Этот тест проверяет ошибки ввода: лимит обязателен, длина периода — нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(1000, 60, "False False False")]
    [InlineData(1000, null, "False False False")]
    [InlineData(null, 60, "True False True")]
    [InlineData(1000, 0, "False True True")]
    [InlineData(0, 731, "True True True")]
    public void CreditInput_ChecksValues(int? limit, int? days, string expected)
    {
        // Arrange
        CreditAccountInput input = new() { Limit = limit, GraceDays = days };

        // Act
        string errors = $"{input.IsLimitInvalid} {input.IsGraceDaysInvalid} {input.IsInvalid}";

        // Assert
        Assert.Equal(expected, errors);
    }

    /*
     * Этот тест проверяет подпись кредитного счёта в списке.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", -300, 15, "вернуть до 12 января 2027, лимит 1 000 ₽")]
    [InlineData("en", -300, 15, "repay by January 12, 2027, limit 1,000 ₽")]
    [InlineData("ru", -300, 0, "вернуть до 28 декабря, лимит 1 000 ₽")]
    [InlineData("ru", -300, -1, "без процентов было до 27 декабря, лимит 1 000 ₽")]
    [InlineData("ru", -300, null, "лимит 1 000 ₽")]
    [InlineData("ru", 0, null, "долга нет, лимит 1 000 ₽")]
    public void GetCredit_ReturnsNote(string language, int balance, int? dueIn, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        CreditAccountDetails account = CreateAccounts(balance, dueIn is null ? null : _today.AddDays(dueIn.Value)).OfType<CreditAccountDetails>().Single();

        // Act
        string note = BudgetLabels.GetCredit(localizer, JanusMask.Visible, account, _today);

        // Assert
        Assert.Equal(expected, note.Replace('\u00a0', ' '));
    }

    /*
     * Этот тест проверяет прогноз кредитного счёта: сегодня долг 300 ₽, лимит 1000 ₽, завтра плановая операция.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(-300, 0, "Добавьте операцию с будущей датой, и здесь появится прогноз.")]
    [InlineData(-300, -200, "За две недели долг будет не больше 500 ₽.")]
    [InlineData(-300, 300, "За две недели долг будет не больше 300 ₽.")]
    [InlineData(-300, -800, "29 декабря долг превысит лимит на 100 ₽.")]
    [InlineData(500, -200, "За две недели долга не будет.")]
    public void GetCreditForecast_DescribesDebt(int balance, int change, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        DailyBalance[] balances = [new(_today, balance), new(_today.AddDays(1), balance + change)];
        OperationDetails[] planned = change == 0 ? [] : [CreateOperation(OperationKind.Expense, 1, Math.Abs(change), _credit, null)];

        // Act
        string forecast = BudgetLabels.GetCreditForecast(localizer, JanusMask.Visible, balances, planned, 1000m, _today);

        // Assert
        Assert.Equal(expected, forecast.Replace('\u00a0', ' '));
    }

    /*
     * Этот тест проверяет напоминание о долге до и после последнего дня без процентов.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 3, "До 31 декабря нужно вернуть ещё 300 ₽ на счёт «Кредитка». В прогноз это не входит.")]
    [InlineData("en", 3, "Another 300 ₽ is due on “Кредитка” by December 31. The forecast does not include it.")]
    [InlineData("ru", -1, "На счёте «Кредитка» остался долг 300 ₽, а период без процентов закончился 27 декабря.")]
    public void GetRepayment_ReturnsReminder(string language, int dueIn, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        CreditRepayment repayment = new(new AccountDetails(_card, "Кредитка", 0m, 0m), _today.AddDays(dueIn), 300m);

        // Act
        string text = BudgetLabels.GetRepayment(localizer, JanusMask.Visible, repayment, _today);

        // Assert
        Assert.Equal(expected, text.Replace('\u00a0', ' '));
    }

    private static AccountDetails[] CreateAccounts(decimal creditBalance, DateOnly? graceEndsOn)
    {
        return
        [
            new AccountDetails(_card, "Карта", 0m, 1000m),
            new AccountDetails(_cash, "Наличные", 0m, 500m),
            new CreditAccountDetails(_credit, "Кредитка", 0m, creditBalance) { Limit = 1000m, GraceDays = 60, GraceEndsOn = graceEndsOn },
        ];
    }

    private static OperationDetails CreateOperation(OperationKind kind, int day, decimal amount, Guid accountId, Guid? targetId)
    {
        return new OperationDetails(Guid.NewGuid(), kind, _today.AddDays(day), amount, accountId, targetId, null, null, null);
    }

    private static IStringLocalizer CreateLocalizer(string language)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;

        return new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .BuildServiceProvider()
            .GetRequiredService<IStringLocalizer<BudgetMudTexts>>();
    }
}
