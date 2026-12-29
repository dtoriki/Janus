/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется метод CreateAll класса FlowLanes.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Строки списка соответствуют выбранной группировке и виду операций.
 * 2. Мелкие группы не складываются в одну.
 */

using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class AccountLanesTests
{
    /*
     * Этот тест проверяет, что для каждой группировки взяты её суммы, отдельно для доходов и расходов.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(FlowGrouping.Category, true, "Зарплата")]
    [InlineData(FlowGrouping.Category, false, "Еда")]
    [InlineData(FlowGrouping.Mcc, true, "6011")]
    [InlineData(FlowGrouping.Mcc, false, "5411")]
    [InlineData(FlowGrouping.Title, true, "Аванс")]
    [InlineData(FlowGrouping.Title, false, "Рынок")]
    public void CreateAll_ReturnsSelectedTotals(FlowGrouping grouping, bool isIncome, string expected)
    {
        // Arrange
        AccountReport report = CreateReport([new CategoryTotal("Еда", 1m)]);

        // Act
        FlowLane[] lanes = FlowLanes.CreateAll(report, grouping, isIncome);

        // Assert
        Assert.Equal([new FlowLane(expected, 1m)], lanes.Select(lane => lane with { IsSensitive = false }));
    }

    /*
     * Этот тест проверяет, что в списке остаются все группы, даже если на рисунке они бы не поместились.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateAll_KeepsSmallGroups()
    {
        // Arrange
        AccountReport report = CreateReport(Enumerable.Range(1, FlowLanes.MAX_COUNT + 2).Select(number => new CategoryTotal($"{number}", number)).ToArray());

        // Act
        FlowLane[] lanes = FlowLanes.CreateAll(report, FlowGrouping.Category, isIncome: false);

        // Assert
        Assert.Equal("8,7,6,5,4,3,2,1", string.Join(',', lanes.Select(lane => lane.Key)));
    }

    private static AccountReport CreateReport(CategoryTotal[] expenses)
    {
        return new AccountReport(
            0m,
            0m,
            [new CategoryTotal("Зарплата", 1m)],
            expenses,
            [new MccTotal("6011", 1m)],
            [new MccTotal("5411", 1m)],
            [new TitleTotal("Аванс", 1m)],
            [new TitleTotal("Рынок", 1m)],
            0m,
            0m,
            null);
    }
}
