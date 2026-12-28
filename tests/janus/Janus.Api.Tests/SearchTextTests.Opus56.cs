/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс SearchText.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Разбиение текста на слова и суммы с разделителями тысяч.
 * 2. Границы суммы, которую означает слово.
 */

using System.Globalization;
using Janus.Api.Services;

namespace Janus.Api.Tests;

public partial class SearchTextTests
{
    /*
     * Этот тест проверяет слова текста: регистр, «ё», повторы, разделители тысяч и отдельно стоящий знак рубля.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("  Мёд  мед ", "мед")]
    [InlineData("Такси 1 500", "такси|1500")]
    [InlineData("1,234,567.89", "1234567.89")]
    [InlineData("1\u00a0500,50\u00a0₽", "1500,50")]
    [InlineData("12 34", "12|34")]
    [InlineData(" ₽ ", "")]
    public void SplitWords_ReturnsNormalizedWords(string text, string expected)
    {
        // Act
        string[] words = SearchText.SplitWords(text);

        // Assert
        Assert.Equal(expected, string.Join('|', words));
    }

    /*
     * Этот тест проверяет границы суммы: чем больше указано знаков, тем они уже. Обычное слово суммой не считается.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("349", "349-350")]
    [InlineData("349,9", "349.9-350.0")]
    [InlineData("+349.90", "349.90-349.91")]
    [InlineData("349,901", null)]
    [InlineData("99999999999999999999999999999999", null)]
    [InlineData("7я", null)]
    public void FindAmounts_ReturnsBounds_WhenWordIsAmount(string word, string? expected)
    {
        // Act
        (decimal From, decimal To)? amounts = SearchText.FindAmounts(word);

        // Assert
        Assert.Equal(expected, amounts is { } found ? string.Create(CultureInfo.InvariantCulture, $"{found.From}-{found.To}") : null);
    }
}
