/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется метод GetSearchSummary класса BudgetLabels.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Итоги найденного, пустой результат и подсказка до поиска.
 */

using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud.Tests;

public partial class SearchSummaryTests
{
    /*
     * Этот тест проверяет строку итогов: сумма, которой нет, не выводится.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 1234, 500, 20000, "Найдено: 1 234 · расходы 500 ₽ · доходы 20 000 ₽")]
    [InlineData("en", 2, 500, 0, "Found: 2 · expenses 500 ₽")]
    [InlineData("ru", 1, 0, 0, "Найдено: 1")]
    [InlineData("ru", 0, 0, 0, "Ничего не найдено. Попробуйте часть слова или другую сумму.")]
    public void GetSearchSummary_ReturnsTotals(string language, int count, int expenses, int income, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);

        // Act
        string summary = BudgetLabels.GetSearchSummary(localizer, JanusMask.Visible, new OperationSearchResult(count, income, expenses, []));

        // Assert
        Assert.Equal(expected, summary.Replace('\u00a0', ' '));
    }

    /*
     * Этот тест проверяет, что до ввода текста вместо итогов показана подсказка.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetSearchSummary_ReturnsHint_BeforeSearch()
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        string summary = BudgetLabels.GetSearchSummary(localizer, JanusMask.Visible, null);

        // Assert
        Assert.StartsWith("Поиск по названию", summary, StringComparison.Ordinal);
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
