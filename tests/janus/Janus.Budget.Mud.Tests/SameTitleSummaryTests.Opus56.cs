/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс SameTitleSummary.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Число операций, у которых изменится категория.
 * 2. Число операций, у которых другая категория будет заменена.
 */

using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class SameTitleSummaryTests
{
    private static readonly SameTitleCount[] _counts = [new("Продукты", 4), new("Дом", 2), new(null, 1)];

    /*
     * Этот тест проверяет, что операции с выбранной категорией не считаются, а без выбранной категории менять нечего.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Продукты", 3)]
    [InlineData(" продукты ", 3)]
    [InlineData("Кафе", 7)]
    [InlineData(" ", 0)]
    [InlineData(null, 0)]
    public void CountChanged_ReturnsOperations_WithAnotherCategory(string? category, int expected)
    {
        // Act
        int count = SameTitleSummary.CountChanged(_counts, category);

        // Assert
        Assert.Equal(expected, count);
    }

    /*
     * Этот тест проверяет, что операции без категории не входят в число заменяемых.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Продукты", 2)]
    [InlineData("Кафе", 6)]
    [InlineData(null, 0)]
    public void CountReplaced_SkipsOperations_WithoutCategory(string? category, int expected)
    {
        // Act
        int count = SameTitleSummary.CountReplaced(_counts, category);

        // Assert
        Assert.Equal(expected, count);
    }
}
