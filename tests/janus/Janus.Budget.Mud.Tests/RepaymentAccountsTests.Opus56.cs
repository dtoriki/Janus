/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс RepaymentAccounts.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Погашенным предлагается тот кредитный счёт, на котором записана операция, а деньги уходят с обычного счёта.
 * 2. Если кредитных счетов несколько и ни один не выбран, счёт выбирает пользователь.
 * 3. Погашением считается только перевод на кредитный счёт.
 * 4. Счёт, указанный раньше для договора, предложен первым.
 */

using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class RepaymentAccountsTests
{
    private const string OWN = "Карта";
    private const string FIRST = "Кредитка 1";
    private const string SECOND = "Кредитка 2";
    private const string BROKERAGE = "Брокерский";

    private static readonly AccountDetails _own = new(Guid.CreateVersion7(), OWN, 0m, 0m, null, null, false);

    private static readonly AccountDetails[] _accounts =
    [
        new BrokerageAccountDetails(_own with { Id = Guid.CreateVersion7(), Name = BROKERAGE }),
        new CreditAccountDetails(_own with { Id = Guid.CreateVersion7(), Name = FIRST }),
        _own,
        new CreditAccountDetails(_own with { Id = Guid.CreateVersion7(), Name = SECOND }),
    ];

    /*
     * Этот тест проверяет, какие счета предложены по выбранным: счёт операции, второй счёт, откуда и какая кредитка.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(FIRST, null, OWN, FIRST)]
    [InlineData(SECOND, null, OWN, SECOND)]
    [InlineData(SECOND, OWN, OWN, SECOND)]
    [InlineData(OWN, SECOND, OWN, SECOND)]
    [InlineData(FIRST, SECOND, FIRST, SECOND)]
    [InlineData(BROKERAGE, FIRST, BROKERAGE, FIRST)]
    [InlineData(OWN, null, OWN, null)]
    public void Suggest_ReturnsAccounts(string account, string? target, string expectedSource, string? expectedCard)
    {
        // Arrange
        Guid accountId = FindId(account)!.Value;

        // Act
        (Guid sourceId, Guid? cardId) = RepaymentAccounts.Suggest(_accounts, accountId, FindId(target));

        // Assert
        Assert.Equal((FindId(expectedSource), FindId(expectedCard)), (sourceId, cardId));
    }

    /*
     * Этот тест проверяет, что единственный кредитный счёт предложен сразу.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Suggest_ReturnsOnlyCard()
    {
        // Arrange
        AccountDetails[] accounts = _accounts.Where(account => account.Name != SECOND).ToArray();

        // Act
        (_, Guid? cardId) = RepaymentAccounts.Suggest(accounts, _own.Id, null);

        // Assert
        Assert.Equal(FindId(FIRST), cardId);
    }

    /*
     * Этот тест проверяет, что счёт договора важнее выбранного, а если он больше не кредитный, предложение прежнее.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(SECOND, SECOND)]
    [InlineData(BROKERAGE, FIRST)]
    public void Suggest_PrefersContractAccount(string contractAccount, string expected)
    {
        // Arrange
        Guid accountId = FindId(FIRST)!.Value;

        // Act
        (_, Guid? cardId) = RepaymentAccounts.Suggest(_accounts, accountId, null, FindId(contractAccount));

        // Assert
        Assert.Equal(FindId(expected), cardId);
    }

    /*
     * Этот тест проверяет, что перевод с кредитного счёта, пополнение без долга и расход погашением не считаются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(OperationKind.Transfer, OWN, FIRST, 100, true)]
    [InlineData(OperationKind.Transfer, OWN, FIRST, 10, true)]
    [InlineData(OperationKind.Transfer, OWN, FIRST, 0, false)]
    [InlineData(OperationKind.Transfer, FIRST, OWN, 0, false)]
    [InlineData(OperationKind.Expense, FIRST, null, 0, false)]
    public void IsRepayment_ChecksTargetAndDebt(OperationKind kind, string account, string? target, int repaid, bool expected)
    {
        // Arrange
        OperationDetails operation = new(
            Guid.CreateVersion7(), kind, new DateOnly(2026, 12, 20), 100m, FindId(account)!.Value, FindId(target), null, null, null)
        {
            Repaid = repaid,
        };

        // Act
        bool isRepayment = RepaymentAccounts.IsRepayment(operation, _accounts);

        // Assert
        Assert.Equal(expected, isRepayment);
    }

    private static Guid? FindId(string? name)
    {
        return _accounts.FirstOrDefault(account => account.Name == name)?.Id;
    }
}
