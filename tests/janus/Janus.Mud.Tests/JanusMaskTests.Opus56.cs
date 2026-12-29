/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются класс JanusMask и компоненты JanusMaskProvider, JanusMaskSwitch, JanusMaskedText,
 * JanusMaskedField и JanusProfileMenu в режиме маски.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Скрытое значение заменяется отметкой, длина которой не зависит от значения.
 * 2. Сохранённый выбор действует с первого вывода, а переключение сохраняется в браузере.
 * 3. Без хранилища браузера значения видны, и их всё равно можно скрыть.
 * 4. На месте отметки стоит размытое слово на языке страницы.
 * 5. Поле ввода и меню профиля не выводят скрытое значение.
 */

using System.Globalization;
using Janus.Mud.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Moq;

namespace Janus.Mud.Tests;

// Вызовы JavaScript здесь только описывают заглушку, поэтому обрабатывать их ошибки не нужно.
#pragma warning disable BL0016

public partial class JanusMaskTests
{
    private const string READ = "localStorage.getItem";
    private const string BLURRED = "<span class=\"janus-masked\">скрыто</span>";

    /*
     * Этот тест проверяет, что метод Protect возвращает значение или отметку одной и той же длины.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(false, "1 250 ₽", "1 250 ₽")]
    [InlineData(true, "1 250 ₽", JanusMask.MASK)]
    [InlineData(true, "Иван И.", JanusMask.MASK)]
    public void Protect_ReturnsValueOrMask(bool isHidden, string value, string expected)
    {
        // Arrange
        JanusMask mask = isHidden ? JanusMask.Hidden : JanusMask.Visible;

        // Act
        string text = mask.Protect(value);

        // Assert
        Assert.Equal(expected, text);
    }

    /*
     * Этот тест проверяет, что скрытое значение заменяется размытым словом, а остальной текст остаётся.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("hidden", "Всего •••• за месяц", $"Всего {BLURRED} за месяц")]
    [InlineData("hidden", "••••", BLURRED)]
    [InlineData("hidden", "Без сумм", "Без сумм")]
    [InlineData("visible", "Карта ••••", "Карта ••••")]
    [InlineData(null, "1 250 ₽", "1 250 ₽")]
    public async Task JanusMaskedText_RendersBlurredWord_WhenHidden(string? saved, string text, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = CreateRenderer(saved);

        // Act
        string html = await RenderAsync<JanusMaskedText>(renderer, new() { [nameof(JanusMaskedText.Text)] = text });

        // Assert
        Assert.Equal(expected, html.Trim());
    }

    /*
     * Этот тест проверяет, что после нажатия значения скрыты, а выбор передан в хранилище браузера.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, "hidden")]
    [InlineData("hidden", "visible")]
    public async Task ToggleAsync_SavesChoice(string? saved, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = CreateRenderer(saved);
        JanusMaskProvider? provider = null;

        // Act
        await RenderProviderAsync(renderer, captured => provider = captured, () => provider!.ToggleAsync());

        // Assert
        Assert.Contains(renderer.JsRuntime.Invocations, call => call.Arguments[^1] is object?[] arguments && arguments.Contains(expected));
    }

    /*
     * Этот тест проверяет, что без доступа к хранилищу значения можно скрыть до закрытия страницы.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ToggleAsync_HidesValues_WhenStorageIsUnavailable()
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        renderer.JsRuntime
            .Setup(runtime => runtime.InvokeAsync<string?>(READ, It.IsAny<object?[]>()))
            .ThrowsAsync(new JSException("Доступ запрещён."));
        JanusMaskProvider? provider = null;

        // Act
        await RenderProviderAsync(renderer, captured => provider = captured, () => provider!.ToggleAsync());

        // Assert
        Assert.True(provider!.Mask.IsHidden);
    }

    /*
     * Этот тест проверяет, что подпись кнопки говорит, что сделает нажатие.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("hidden", "Показать личные данные")]
    [InlineData("visible", "Скрыть личные данные")]
    public async Task JanusMaskSwitch_NamesAction(string saved, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = CreateRenderer(saved);

        // Act
        string html = await RenderAsync<JanusMaskSwitch>(renderer, []);

        // Assert
        Assert.Contains($"aria-label=\"{expected}\"", html);
    }

    /*
     * Этот тест проверяет, что в поле без фокуса скрытое значение не выводится.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("hidden", false)]
    [InlineData("visible", true)]
    public async Task JanusMaskedField_RendersValue_OnlyWhenVisible(string saved, bool isShown)
    {
        // Arrange
        await using ComponentRenderer renderer = CreateRenderer(saved);

        // Act
        string html = await RenderAsync<JanusMaskedField>(renderer, new() { [nameof(JanusMaskedField.Value)] = "7777" });

        // Assert
        Assert.Equal(isShown, html.Contains("7777"));
    }

    /*
     * Этот тест проверяет, что кнопка меню профиля в режиме маски не выдаёт первую букву имени.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("hidden", false)]
    [InlineData("visible", true)]
    public async Task JanusProfileMenu_RendersInitial_OnlyWhenVisible(string saved, bool isShown)
    {
        // Arrange
        await using ComponentRenderer renderer = CreateRenderer(saved);

        // Act
        string html = await RenderAsync<JanusProfileMenu>(renderer, new() { [nameof(JanusProfileMenu.Name)] = "Щукин" });

        // Assert
        Assert.Equal(isShown, html.Contains('Щ'));
    }

    private static ComponentRenderer CreateRenderer(string? saved)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru");
        ComponentRenderer renderer = new();
        renderer.JsRuntime
            .Setup(runtime => runtime.InvokeAsync<string?>(READ, It.IsAny<object?[]>()))
            .ReturnsAsync(saved);

        return renderer;
    }

    private static Task<string> RenderAsync<TComponent>(ComponentRenderer renderer, Dictionary<string, object?> parameters)
        where TComponent : IComponent
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent<TComponent>(0);
            builder.AddMultipleAttributes(1, parameters!);
            builder.CloseComponent();
        };

        return renderer.RenderAsync<JanusMaskProvider>(new() { [nameof(JanusMaskProvider.ChildContent)] = content });
    }

    private static Task<string> RenderProviderAsync(ComponentRenderer renderer, Action<JanusMaskProvider> captured, Func<Task> action)
    {
        RenderFragment host = builder =>
        {
            builder.OpenComponent<JanusMaskProvider>(0);
            builder.AddComponentReferenceCapture(1, provider => captured((JanusMaskProvider)provider));
            builder.CloseComponent();
        };

        return renderer.RenderAsync<CascadingValue<string>>(new()
        {
            [nameof(CascadingValue<string>.Value)] = string.Empty,
            [nameof(CascadingValue<string>.ChildContent)] = host,
        }, action);
    }
}
