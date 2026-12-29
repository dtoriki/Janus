/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс MoneyText.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Лишняя цифра в копейках не превращает копейки в тысячи.
 * 2. Разделители тысяч и копеек читаются по правилам языка страницы.
 * 3. Знаки и размер групп задаёт культура.
 * 4. Показанная сумма читается обратно без изменений.
 */

using System.Globalization;

namespace Janus.Budget.Mud.Tests;

public partial class MoneyTextGroupingTests
{
    /*
     * Этот тест проверяет, что по-русски запятая и точка отделяют только копейки: тысячами они не считаются.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("150,555")]
    [InlineData("150.555")]
    [InlineData("1,500")]
    [InlineData("1500,555")]
    [InlineData("1 500,555")]
    [InlineData("1,250.75")]
    [InlineData("1.234.567")]
    [InlineData("1.234.567,89")]
    public void TryParse_ReturnsFalse_WhenRussianAmountIsWrong(string text)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru");

        // Act
        bool isParsed = MoneyText.TryParse(text, out _);

        // Assert
        Assert.False(isParsed);
    }

    /*
     * Этот тест проверяет, что по-английски запятая отделяет только верные группы тысяч, а копейки отделяет точка.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("150.555")]
    [InlineData("1500,555")]
    [InlineData("1500,55")]
    [InlineData("0,5")]
    [InlineData("0,500")]
    [InlineData(",500")]
    [InlineData("1,50.25")]
    [InlineData("1,2345,678")]
    [InlineData("1.234.567")]
    [InlineData("1.234,56")]
    public void TryParse_ReturnsFalse_WhenEnglishAmountIsWrong(string text)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en");

        // Act
        bool isParsed = MoneyText.TryParse(text, out _);

        // Assert
        Assert.False(isParsed);
    }

    /*
     * Этот тест проверяет верно записанные суммы с тысячами, копейками и знаком на двух языках.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", "1 234 567,89", "1234567.89")]
    [InlineData("ru", "1500.55", "1500.55")]
    [InlineData("ru", "-1 500", "-1500")]
    [InlineData("ru", ",5", "0.5")]
    [InlineData("ru", "1500,", "1500")]
    [InlineData("en", "150,555", "150555")]
    [InlineData("en", "12,345,678", "12345678")]
    [InlineData("en", "1,234,567.89", "1234567.89")]
    [InlineData("en", "-1,500", "-1500")]
    [InlineData("en", ".5", "0.5")]
    public void TryParse_ReadsAmount_WhenGroupsAreCorrect(string language, string text, string expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);

        // Act
        _ = MoneyText.TryParse(text, out decimal amount);

        // Assert
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
    }

    /*
     * Этот тест проверяет, что знаки и размер групп берутся из культуры, а не заданы для двух языков:
     * по-немецки тысячи отделяет точка, а на хинди группы после первой состоят из двух цифр.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("de", "1.234.567,89", "1234567.89")]
    [InlineData("de", "150.55", null)]
    [InlineData("hi", "12,34,567.89", "1234567.89")]
    [InlineData("hi", "1,234,567", null)]
    public void TryParse_UsesRulesOfCulture(string language, string text, string? expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);

        // Act
        string? amount = MoneyText.TryParse(text, out decimal value) ? value.ToString(CultureInfo.InvariantCulture) : null;

        // Assert
        Assert.Equal(expected, amount);
    }

    /*
     * Этот тест проверяет, что сумма, которую показало поле, читается на том же языке как та же сумма.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", "1234567.89")]
    [InlineData("ru", "150555")]
    [InlineData("ru", "-1500.5")]
    [InlineData("en", "1234567.89")]
    [InlineData("en", "150555")]
    [InlineData("en", "-1500.5")]
    public void TryParse_ReadsFormattedAmount(string language, string text)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);
        decimal expected = decimal.Parse(text, CultureInfo.InvariantCulture);

        // Act
        _ = MoneyText.TryParse(MoneyText.FormatInput(expected), out decimal amount);

        // Assert
        Assert.Equal(expected, amount);
    }
}
