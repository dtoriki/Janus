/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс SavingsAccountInput.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Ставка с запятой или точкой читается одинаково на любом языке.
 */

using System.Globalization;
using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class SavingsAccountInputTests
{
    /*
     * Этот тест проверяет ставку, которая уходит на сервер. Текст ставки остаётся прежним и после смены языка.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", "8,75", "8.75")]
    [InlineData("ru", "8.75 %", "8.75")]
    [InlineData("en", "8.75", "8.75")]
    [InlineData("en", "8,75", "8.75")]
    [InlineData("en", "8,755", null)]
    [InlineData("ru", "8.755", null)]
    [InlineData("ru", "101", null)]
    [InlineData("ru", "-5", null)]
    public void CreateRequest_ReadsRate_InAnyLanguage(string language, string text, string? expected)
    {
        // Arrange
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);
        SavingsAccountInput input = new() { Basis = InterestBasis.DailyBalance, RateText = text };

        // Act
        decimal? rate = ((SaveSavingsAccountRequest)input.CreateRequest(0m, new DateOnly(2026, 12, 30))).Rate;

        // Assert
        Assert.Equal(expected, rate?.ToString(CultureInfo.InvariantCulture));
    }
}
