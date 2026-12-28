/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс HomeViewStorage.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Чтение сохранённого вида, пустого и испорченного значения.
 * 2. Чтение и сохранение группировки отдельно от вида.
 * 3. Работа без доступа к хранилищу браузера.
 */

using Janus.Budget.Mud;
using Janus.Web.Services;
using Microsoft.JSInterop;
using Moq;

namespace Janus.Web.Tests;

// Вызовы JavaScript здесь только описывают заглушку, поэтому обрабатывать их ошибки не нужно.
#pragma warning disable BL0016

public partial class HomeViewStorageTests
{
    /*
     * Этот тест проверяет, что непонятное значение заменяется видом «Поток».
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("time", "Time")]
    [InlineData("flow", "Flow")]
    [InlineData("7", "Flow")]
    [InlineData("other", "Flow")]
    [InlineData(null, "Flow")]
    public async Task ReadAsync_ReturnsSavedView(string? saved, string expected)
    {
        // Arrange
        Mock<IJSRuntime> jsRuntime = new();
        jsRuntime.Setup(runtime => runtime.InvokeAsync<string?>("localStorage.getItem", It.IsAny<object?[]?>())).ReturnsAsync(saved);
        HomeViewStorage storage = new(jsRuntime.Object);

        // Act
        HomeView view = await storage.ReadAsync();

        // Assert
        Assert.Equal(expected, view.ToString());
    }

    /*
     * Этот тест проверяет, что непонятное значение заменяется группировкой по категориям.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("mcc", "Mcc")]
    [InlineData("title", "Title")]
    [InlineData("category", "Category")]
    [InlineData("7", "Category")]
    [InlineData(null, "Category")]
    public async Task ReadGroupingAsync_ReturnsSavedGrouping(string? saved, string expected)
    {
        // Arrange
        Mock<IJSRuntime> jsRuntime = new();
        jsRuntime.Setup(runtime => runtime.InvokeAsync<string?>("localStorage.getItem", new object?[] { "janus-home-grouping" })).ReturnsAsync(saved);
        HomeViewStorage storage = new(jsRuntime.Object);

        // Act
        FlowGrouping grouping = await storage.ReadGroupingAsync();

        // Assert
        Assert.Equal(expected, grouping.ToString());
    }

    /*
     * Этот тест проверяет, что непонятное значение заменяется стоимостью брокерского счёта.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("candles", "Candles")]
    [InlineData("other", "Value")]
    [InlineData(null, "Value")]
    public async Task ReadBrokerageAsync_ReturnsSavedView(string? saved, string expected)
    {
        // Arrange
        Mock<IJSRuntime> jsRuntime = new();
        jsRuntime.Setup(runtime => runtime.InvokeAsync<string?>("localStorage.getItem", new object?[] { "janus-brokerage-view" })).ReturnsAsync(saved);
        HomeViewStorage storage = new(jsRuntime.Object);

        // Act
        BrokerageView view = await storage.ReadBrokerageAsync();

        // Assert
        Assert.Equal(expected, view.ToString());
    }

    /*
     * Этот тест проверяет, что группировка сохраняется под своим ключом и не затирает выбранный вид.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task SaveGroupingAsync_WritesOwnKey()
    {
        // Arrange
        Mock<IJSRuntime> jsRuntime = new();
        HomeViewStorage storage = new(jsRuntime.Object);

        // Act
        await storage.SaveGroupingAsync(FlowGrouping.Mcc);

        // Assert
        Assert.Equal(["janus-home-grouping", "mcc"], (object?[])jsRuntime.Invocations.Single().Arguments[1]);
    }

    /*
     * Этот тест проверяет, что страница открывается, даже если браузер запрещает данные сайтов.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ReadAsync_ReturnsFlow_WhenStorageIsBlocked()
    {
        // Arrange
        Mock<IJSRuntime> jsRuntime = new();
        jsRuntime.Setup(runtime => runtime.InvokeAsync<string?>(It.IsAny<string>(), It.IsAny<object?[]?>())).ThrowsAsync(new JSException("Access is denied"));
        HomeViewStorage storage = new(jsRuntime.Object);

        // Act
        HomeView view = await storage.ReadAsync();

        // Assert
        Assert.Equal(HomeView.Flow, view);
    }
}
