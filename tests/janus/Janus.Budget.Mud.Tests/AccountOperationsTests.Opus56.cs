/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс AccountOperations.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Знак изменения остатка счёта у дохода, расхода и перевода.
 * 2. Замена переводов доходами и расходами счёта.
 */

using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class AccountOperationsTests
{
    private static readonly Guid _account = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _other = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /*
     * Этот тест проверяет знак изменения: входящий перевод прибавляет деньги, исходящий убавляет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(OperationKind.Income, false, 100)]
    [InlineData(OperationKind.Expense, false, -100)]
    [InlineData(OperationKind.Transfer, false, -100)]
    [InlineData(OperationKind.Transfer, true, 100)]
    public void GetChange_ReturnsSignedAmount(OperationKind kind, bool isIncoming, int expected)
    {
        // Arrange
        OperationDetails operation = CreateOperation(kind, isIncoming);

        // Act
        decimal change = AccountOperations.GetChange(operation, _account);

        // Assert
        Assert.Equal(expected, change);
    }

    /*
     * Этот тест проверяет, что перевод становится доходом или расходом, а остальные операции не меняются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(OperationKind.Income, false, OperationKind.Income)]
    [InlineData(OperationKind.Expense, false, OperationKind.Expense)]
    [InlineData(OperationKind.Transfer, false, OperationKind.Expense)]
    [InlineData(OperationKind.Transfer, true, OperationKind.Income)]
    public void Project_ReplacesTransfers(OperationKind kind, bool isIncoming, OperationKind expected)
    {
        // Arrange
        OperationDetails operation = CreateOperation(kind, isIncoming);

        // Act
        OperationDetails[] operations = AccountOperations.Project([operation], _account);

        // Assert
        Assert.Equal([operation with { Kind = expected }], operations);
    }

    private static OperationDetails CreateOperation(OperationKind kind, bool isIncoming)
    {
        Guid? target = kind == OperationKind.Transfer ? (isIncoming ? _account : _other) : null;

        return new OperationDetails(Guid.Empty, kind, new DateOnly(2026, 12, 26), 100m, isIncoming ? _other : _account, target, null, null, null);
    }
}
