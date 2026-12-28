/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс ImportAccountChoice.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Счёт и вид подставлены по выписке и по выбранному счёту.
 * 2. Условия кредита, долг и последний день без процентов уходят на сервер.
 * 3. Без лимита или остатка загрузить выписку нельзя.
 * 4. Счёт, от которого известен только номер, по умолчанию не создаётся, а узнанный брокерский создаётся.
 */

using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class ImportAccountChoiceTests
{
    private const string NUMBER = "40817810000000001234";

    private static readonly DateOnly _today = new(2026, 12, 28);
    private static readonly AccountDetails _card = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Карта", 0m, 900m);
    private static readonly CreditAccountDetails _credit = new(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Кредитка", 0m, -300m)
    {
        Limit = 1000m,
        GraceEndsOn = new DateOnly(2027, 1, 15),
        IsGraceEndManual = true,
    };

    private static readonly BrokerageAccountDetails _brokerage = new(
        new AccountDetails(Guid.Parse("44444444-4444-4444-4444-444444444444"), "Брокерский", 0m, 200m));

    /*
     * Этот тест проверяет, что вид нового счёта подставлен по выписке, а вид существующего остаётся своим.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("new", AccountKinds.CREDIT, true)]
    [InlineData("new", null, false)]
    [InlineData("card", AccountKinds.CREDIT, false)]
    [InlineData("credit", null, true)]
    public void IsCredit_FollowsAccount(string target, string? kind, bool expected)
    {
        // Arrange
        Guid? accountId = target switch
        {
            "card" => _card.Id,
            "credit" => _credit.Id,
            _ => null,
        };

        // Act
        ImportAccountChoice choice = CreateChoice(accountId, kind);

        // Assert
        Assert.Equal(expected, choice.IsCredit);
    }

    /*
     * Этот тест проверяет, что вид из выписки подсказан, только если у существующего счёта он другой.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("card", AccountKinds.CREDIT, AccountKinds.CREDIT)]
    [InlineData("card", AccountKinds.BROKERAGE, AccountKinds.BROKERAGE)]
    [InlineData("brokerage", AccountKinds.BROKERAGE, null)]
    [InlineData("card", null, null)]
    [InlineData("new", AccountKinds.BROKERAGE, null)]
    public void SuggestedKind_FollowsStatement(string target, string? kind, string? expected)
    {
        // Arrange
        Guid? accountId = target switch
        {
            "card" => _card.Id,
            "brokerage" => _brokerage.Id,
            _ => null,
        };

        // Act
        ImportAccountChoice choice = CreateChoice(accountId, kind);

        // Assert
        Assert.Equal(expected, choice.SuggestedKind?.Kind);
    }

    /*
     * Этот тест проверяет, что узнанный по номеру брокерский счёт предложено создать с подсказанным названием.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_CreatesBrokerage_FromCounterparty()
    {
        // Arrange
        StatementAccount source = new(NUMBER, string.Empty, 1, 100m, 0m, null, AccountKinds.BROKERAGE);
        ImportAccountChoice choice = new(source, [_card], isCounterparty: true, "Брокерский счёт") { Amount = 30m };

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Equal(
            new ImportAccountRequest()
            {
                Number = NUMBER,
                Name = "Брокерский счёт",
                Balance = 30m,
                Settings = new SaveBrokerageAccountRequest() { Name = "Брокерский счёт" },
            },
            request);
    }

    /*
     * Этот тест проверяет, что вид передаётся, когда брокерский счёт делают обычным: иначе сервер оставил бы прежний.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_ContainsSettings_WhenBrokerageBecomesOrdinary()
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(_brokerage.Id, null);
        choice.Kind = choice.Kinds[0];

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Equal(new SaveAccountRequest() { Name = "Брокерский" }, request.Settings);
    }

    /*
     * Этот тест проверяет запрос нового кредитного счёта: долг стал отрицательным остатком, условия переданы.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_ContainsCreditTerms()
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(null, AccountKinds.CREDIT);
        choice.Amount = 300m;
        CreditAccountInput input = (CreditAccountInput)choice.Kind;
        input.Limit = 1000m;
        input.GraceEndsOn = new DateTime(2027, 1, 15);

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Equal(
            new ImportAccountRequest()
            {
                Number = NUMBER,
                Name = "Счёт",
                Balance = -300m,
                Settings = new SaveCreditAccountRequest() { Name = "Счёт", Limit = 1000m, GraceEndsOn = new DateOnly(2027, 1, 15), Today = _today },
            },
            request);
    }

    /*
     * Этот тест проверяет, что без долга последний день без процентов не передаётся.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_OmitsGraceEnd_WhenThereIsNoDebt()
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(null, AccountKinds.CREDIT);
        choice.Amount = 0m;
        ((CreditAccountInput)choice.Kind).GraceEndsOn = new DateTime(2027, 1, 15);

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Null(((SaveCreditAccountRequest)request.Settings!).GraceEndsOn);
    }

    /*
     * Этот тест проверяет, что условия существующего кредитного счёта сохраняются, даже если долг не введён заново.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_KeepsTerms_WhenAmountIsNotEntered()
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(_credit.Id, null);

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Equal(
            new SaveCreditAccountRequest() { Name = "Кредитка", Limit = 1000m, GraceEndsOn = _credit.GraceEndsOn, Today = _today },
            request.Settings);
    }

    /*
     * Этот тест проверяет, что вид обычного счёта не передаётся: сервер оставит его прежним.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_OmitsSettings_OfOrdinaryAccount()
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(_card.Id, null);

        // Act
        ImportAccountRequest request = choice.CreateRequest(_today);

        // Assert
        Assert.Null(request.Settings);
    }

    /*
     * Этот тест проверяет, что новому счёту нужен остаток, а кредитному ещё и лимит.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, null, true)]
    [InlineData(null, 100, false)]
    [InlineData(AccountKinds.CREDIT, 100, true)]
    public void IsInvalid_WhenRequiredFieldIsEmpty(string? kind, int? amount, bool expected)
    {
        // Arrange
        ImportAccountChoice choice = CreateChoice(null, kind);

        // Act
        choice.Amount = amount;

        // Assert
        Assert.Equal(expected, choice.IsInvalid);
    }

    /*
     * Этот тест проверяет, что незнакомый номер по умолчанию только сохраняется, а знакомый связан со счётом.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Counterparty_IsSkipped_WhenUnknown(bool isKnown, bool expected)
    {
        // Arrange
        StatementAccount source = new(NUMBER, string.Empty, 1, 100m, 0m, isKnown ? _card.Id : null);

        // Act
        ImportAccountChoice choice = new(source, [_card], isCounterparty: true);

        // Assert
        Assert.Equal(expected, choice.IsSkipped);
    }

    private static ImportAccountChoice CreateChoice(Guid? accountId, string? kind)
    {
        return new ImportAccountChoice(new StatementAccount(NUMBER, "Счёт", 1, 0m, 100m, accountId, kind), [_card, _credit, _brokerage]);
    }
}
