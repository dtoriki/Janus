/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс MoneyField при смене языка открытой страницы.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Введённая сумма выводится заново с разделителями нового языка.
 */

using System.Globalization;
using Janus.Budget.Mud.Components;
using Janus.Mud.Tests;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Janus.Budget.Mud.Tests;

public partial class MoneyFieldLanguageTests
{
    /*
     * Этот тест проверяет, что после смены языка в поле нет разделителей прежнего языка:
     * иначе после правки одной цифры «1,500» прочиталось бы по-русски как полтора рубля.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("en", "ru", "value=\"1\u00a0500,50\"")]
    [InlineData("ru", "en", "value=\"1,500.50\"")]
    public async Task Text_UsesSeparatorsOfNewLanguage(string first, string second, string expected)
    {
        // Arrange
        await using ComponentRenderer renderer = new();
        LanguagePage? page = null;
        Dictionary<string, object?> parameters = new()
        {
            [nameof(LanguagePage.Language)] = first,
            [nameof(LanguagePage.OnCreated)] = (Action<LanguagePage>)(created => page = created),
        };

        // Act
        string html = await renderer.RenderAsync<LanguagePage>(parameters, () =>
        {
            page!.Select(second);

            return Task.CompletedTask;
        });

        // Assert
        Assert.Contains(expected, html);
    }

    // Страница с полем суммы, язык которой меняется без перезагрузки.
    private sealed class LanguagePage : ComponentBase
    {
        [Parameter]
        public string Language { get; set; } = string.Empty;

        [Parameter]
        public Action<LanguagePage>? OnCreated { get; set; }

        public void Select(string language)
        {
            Language = language;
            StateHasChanged();
        }

        protected override void OnInitialized()
        {
            OnCreated?.Invoke(this);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<CultureInfo>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<CultureInfo>.Value), CultureInfo.GetCultureInfo(Language));
            builder.AddComponentParameter(2, nameof(CascadingValue<CultureInfo>.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent<MoneyField>(0);
                content.AddComponentParameter(1, nameof(MoneyField.Value), (decimal?)1500.5m);
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }
}
