/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс JanusCarousel.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Выбранная карточка в центре, соседние по бокам, остальные скрыты.
 * 2. Поля невыбранных карточек недоступны.
 * 3. Вкладки есть, только если карточек несколько, и отмечают ошибки.
 * 4. Стрелка, за которой карточек нет, отключена.
 */

using System.Text.RegularExpressions;
using Janus.Mud.Components;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Tests;

public partial class JanusCarouselTests
{
    /*
     * Этот тест проверяет место каждой карточки. Номер за пределами списка заменяется ближайшим.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(0, "current next after after")]
    [InlineData(1, "previous current next after")]
    [InlineData(3, "before before previous current")]
    [InlineData(9, "before before previous current")]
    public async Task JanusCarousel_PlacesSlides(int selectedIndex, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusCarousel<string>>(CreateParameters(["a", "b", "c", "d"], selectedIndex));

        // Assert
        Assert.Equal(expected, string.Join(' ', SlidePosition().Matches(html).Select(match => match.Groups[1].Value)));
    }

    /*
     * Этот тест проверяет, что недоступны все карточки, кроме выбранной.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusCarousel_DisablesOtherSlides()
    {
        // Arrange
        await using ComponentRenderer renderer = new();

        // Act
        string html = await renderer.RenderAsync<JanusCarousel<string>>(CreateParameters(["a", "b", "c"], 1));

        // Assert
        Assert.Equal(["a", "c"], InertContent().Matches(html).Select(match => match.Groups[1].Value));
    }

    /*
     * Этот тест проверяет, что единственная карточка выводится без вкладок.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    public async Task JanusCarousel_RendersTabs_ForSeveralItems(int count, int expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        string[] items = Enumerable.Range(0, count).Select(index => $"item{index}").ToArray();

        // Act
        string html = await renderer.RenderAsync<JanusCarousel<string>>(CreateParameters(items, 0));

        // Assert
        Assert.Equal(expected, html.Split("role=\"tab\"").Length - 1);
    }

    /*
     * Этот тест проверяет, что отмечены только вкладки карточек с ошибкой.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task JanusCarousel_MarksInvalidTab()
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        Dictionary<string, object?> parameters = CreateParameters(["a", "b", "c"], 0);
        parameters[nameof(JanusCarousel<string>.IsInvalid)] = (Func<string, bool>)(item => item == "b");

        // Act
        string html = await renderer.RenderAsync<JanusCarousel<string>>(parameters);

        // Assert
        Assert.Single(html.Split("janus-carousel__mark").Skip(1));
    }

    /*
     * Этот тест проверяет, что на первой карточке отключена стрелка назад, на последней — вперёд, а у единственной стрелок нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(3, 0, "true false")]
    [InlineData(3, 1, "false false")]
    [InlineData(3, 2, "false true")]
    [InlineData(1, 0, "")]
    public async Task JanusCarousel_DisablesArrow_AtEdge(int count, int selectedIndex, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        string[] items = Enumerable.Range(0, count).Select(index => $"item{index}").ToArray();

        // Act
        string html = await renderer.RenderAsync<JanusCarousel<string>>(CreateParameters(items, selectedIndex));

        // Assert
        Assert.Equal(expected, string.Join(' ', DisabledArrow().Matches(html).Select(match => match.Groups[1].Value)));
    }

    private static Dictionary<string, object?> CreateParameters(string[] items, int selectedIndex)
    {
        RenderFragment<string> content = item => builder => builder.AddContent(0, item);

        return new Dictionary<string, object?>()
        {
            [nameof(JanusCarousel<string>.Items)] = items,
            [nameof(JanusCarousel<string>.SelectedIndex)] = selectedIndex,
            [nameof(JanusCarousel<string>.Label)] = "Счета",
            [nameof(JanusCarousel<string>.TabContent)] = content,
            [nameof(JanusCarousel<string>.ChildContent)] = content,
        };
    }

    [GeneratedRegex("janus-carousel__slide--(\\w+)")]
    private static partial Regex SlidePosition();

    [GeneratedRegex("aria-disabled=\"(\\w+)\"")]
    private static partial Regex DisabledArrow();

    [GeneratedRegex(" inert[^>]*>([^<]*)<")]
    private static partial Regex InertContent();
}
