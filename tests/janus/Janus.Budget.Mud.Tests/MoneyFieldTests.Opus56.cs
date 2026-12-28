/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс MoneyField.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Введённый ноль — такая же сумма, как любая другая.
 * 2. Пустое поле означает заданную для него сумму, а если она не задана, суммы нет.
 * 3. Текст, который не читается как сумма, пустым полем не считается.
 */

using System.Globalization;
using Janus.Budget.Mud.Components;

namespace Janus.Budget.Mud.Tests;

public partial class MoneyFieldTests
{
    /*
     * Этот тест проверяет сумму, которую даёт текст поля.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("0", null, "0")]
    [InlineData("0", 0, "0")]
    [InlineData("", 0, "0")]
    [InlineData(" ", 0, "0")]
    [InlineData(null, 0, "0")]
    [InlineData("", null, null)]
    [InlineData("абв", 0, null)]
    [InlineData("1 250", 0, "1250")]
    public void Read_ReturnsAmount(string? text, int? emptyAmount, string? expected)
    {
        // Arrange
        decimal? empty = emptyAmount;

        // Act
        decimal? amount = MoneyField.Read(text, empty);

        // Assert
        Assert.Equal(expected, amount?.ToString(CultureInfo.InvariantCulture));
    }
}
