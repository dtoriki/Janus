using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Janus.Mud.Components;

/// <summary>
/// Передаёт содержимому маску чувствительных данных и хранит выбор пользователя в браузере.
/// </summary>
/// <remarks>
/// Содержимое выводится после чтения выбора: иначе скрытые значения были бы видны при открытии страницы.
/// Маска приходит каскадным параметром типа <see cref="JanusMask"/>, и при переключении всё, что её получает, выводится заново.
/// </remarks>
public partial class JanusMaskProvider : ComponentBase
{
    private const string STORAGE_KEY = "janus-mask";
    private const string HIDDEN = "hidden";
    private const string VISIBLE = "visible";

    private bool _isLoaded;

    /// <summary>
    /// Возвращает или задаёт среду выполнения JavaScript.
    /// </summary>
    [Inject]
    private IJSRuntime JsRuntime { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт содержимое, которому доступна маска.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Возвращает действующую маску.
    /// </summary>
    public JanusMask Mask { get; private set; } = JanusMask.Visible;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusMaskProvider"/>.
    /// </summary>
    public JanusMaskProvider()
    {
    }

    /// <summary>
    /// Скрывает видимые значения или показывает скрытые и сохраняет выбор в браузере.
    /// </summary>
    /// <returns>Задача, завершающаяся после сохранения.</returns>
    public async Task ToggleAsync()
    {
        Mask = Mask.IsHidden ? JanusMask.Visible : JanusMask.Hidden;
        StateHasChanged();

        try
        {
            await JsRuntime.InvokeVoidAsync("localStorage.setItem", STORAGE_KEY, Mask.IsHidden ? HIDDEN : VISIBLE);
        }
        catch (JSException)
        {
            // Браузер запрещает данные сайтов: выбор действует до закрытия страницы.
        }
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        try
        {
            string? saved = await JsRuntime.InvokeAsync<string?>("localStorage.getItem", STORAGE_KEY);
            Mask = saved == HIDDEN ? JanusMask.Hidden : JanusMask.Visible;
        }
        catch (JSException)
        {
            // Браузер запрещает данные сайтов: значения видны, пока их не скроют.
        }

        _isLoaded = true;
    }
}
