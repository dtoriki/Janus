/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс ContractNumbersText.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Номера договоров разбираются из одного поля с любыми разделителями и знаком номера.
 * 2. Пустое поле верно, а текст без цифр и слишком короткий номер — нет.
 * 3. Номера счёта выводятся через запятую.
 */

namespace Janus.Budget.Mud.Tests;

public partial class ContractNumbersTextTests
{
    /*
     * Этот тест проверяет, какие номера найдены в тексте поля.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("1234567", "1234567")]
    [InlineData("№1234567", "1234567")]
    [InlineData("N 1234567", "1234567")]
    [InlineData("1234567, AB-0001;1234567  12345/A", "1234567|AB-0001|12345/A")]
    public void Parse_ReturnsNumbers(string? text, string expected)
    {
        // Act
        string[] numbers = ContractNumbersText.Parse(text);

        // Assert
        Assert.Equal(expected, string.Join('|', numbers));
    }

    /*
     * Этот тест проверяет, какой текст поля можно сохранить.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, true)]
    [InlineData("1234567, AB-0001", true)]
    [InlineData("1234567, 12", false)]
    [InlineData("аренда", false)]
    [InlineData("1234567.", false)]
    public void IsValid_ChecksEveryNumber(string? text, bool expected)
    {
        // Act
        bool isValid = ContractNumbersText.IsValid(text);

        // Assert
        Assert.Equal(expected, isValid);
    }

    /*
     * Этот тест проверяет, что номера счёта выводятся в поле через запятую.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Format_JoinsNumbers()
    {
        // Act
        string text = ContractNumbersText.Format(["1234567", "AB-0001"]);

        // Assert
        Assert.Equal("1234567, AB-0001", text);
    }
}
