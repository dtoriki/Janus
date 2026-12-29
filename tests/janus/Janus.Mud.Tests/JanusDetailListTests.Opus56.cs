/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс JanusDetailList.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Открыта форма только выбранного элемента, формы остальных остаются в разметке.
 * 2. Строка сообщает, раскрыта ли её форма, и связана с ней.
 * 3. Единственный элемент выводится без строк.
 * 4. Отмечены только строки с ошибкой.
 * 5. Общее содержимое под формой.
 */

using System.Text.RegularExpressions;
using Janus.Mud.Components;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Tests;

public partial class JanusDetailListTests
{
    /*
     * Этот тест проверяет, какая строка раскрыта. Номер за пределами списка заменяется ближайшим.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(0, "true false false")]
    [InlineData(1, "false true false")]
    [InlineData(9, "false false true")]
    public async Task JanusDetailList_ExpandsSelectedRow(int selectedIndex, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(CreateParameters(["a", "b", "c"], selectedIndex));

        // Assert
        Assert.Equal(expected, string.Join(' ', ExpandedRow().Matches(html).Select(match => match.Groups[1].Value)));
    }

    /*
     * Этот тест проверяет, что формы невыбранных элементов скрыты, но остаются в разметке: введённое в них сохраняется.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusDetailList_HidesOtherForms()
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(CreateParameters(["a", "b", "c"], 1));

        // Assert
        Assert.Equal(["form a", "form c"], HiddenForm().Matches(html).Select(match => match.Groups[1].Value));
    }

    /*
     * Этот тест проверяет, что каждая строка указывает на существующую форму.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusDetailList_ConnectsRowsWithForms()
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(CreateParameters(["a", "b"], 0));

        // Assert
        Assert.Equal(
            FormId().Matches(html).Select(match => match.Groups[1].Value),
            ControlledId().Matches(html).Select(match => match.Groups[1].Value));
    }

    /*
     * Этот тест проверяет, что единственный элемент выводится без строк.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    public async Task JanusDetailList_RendersRows_ForSeveralItems(int count, int expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        string[] items = Enumerable.Range(0, count).Select(index => $"item{index}").ToArray();

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(CreateParameters(items, 0));

        // Assert
        Assert.Equal(expected, ExpandedRow().Count(html));
    }

    /*
     * Этот тест проверяет, что отмечена только строка с ошибкой.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusDetailList_MarksInvalidRow()
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        Dictionary<string, object?> parameters = CreateParameters(["a", "b", "c"], 0);
        parameters[nameof(JanusDetailList<string>.IsInvalid)] = (Func<string, bool>)(item => item == "b");

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(parameters);

        // Assert
        Assert.Single(html.Split("janus-detail-list__mark").Skip(1));
    }

    /*
     * Этот тест проверяет, что общее содержимое выводится один раз, а не в каждой форме.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusDetailList_RendersFooterOnce()
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        Dictionary<string, object?> parameters = CreateParameters(["a", "b", "c"], 0);
        parameters[nameof(JanusDetailList<string>.FooterContent)] = (RenderFragment)(builder => builder.AddContent(0, "footer text"));

        // Act
        string html = await renderer.RenderAsync<JanusDetailList<string>>(parameters);

        // Assert
        Assert.Single(html.Split("footer text").Skip(1));
    }

    private static Dictionary<string, object?> CreateParameters(string[] items, int selectedIndex)
    {
        RenderFragment<string> name = item => builder => builder.AddContent(0, item);
        RenderFragment<string> form = item => builder => builder.AddMarkupContent(0, $"<i>form {item}</i>");

        return new Dictionary<string, object?>()
        {
            [nameof(JanusDetailList<string>.Items)] = items,
            [nameof(JanusDetailList<string>.SelectedIndex)] = selectedIndex,
            [nameof(JanusDetailList<string>.Label)] = "Счета",
            [nameof(JanusDetailList<string>.RowContent)] = name,
            [nameof(JanusDetailList<string>.TitleContent)] = name,
            [nameof(JanusDetailList<string>.ChildContent)] = form,
        };
    }

    [GeneratedRegex("aria-expanded=\"(\\w+)\"")]
    private static partial Regex ExpandedRow();

    [GeneratedRegex(" hidden[^>]*>.*?<i>([^<]*)</i>", RegexOptions.Singleline)]
    private static partial Regex HiddenForm();

    [GeneratedRegex("<div id=\"([^\"]+-panel-\\d)\"")]
    private static partial Regex FormId();

    [GeneratedRegex("aria-controls=\"([^\"]+)\"")]
    private static partial Regex ControlledId();
}
