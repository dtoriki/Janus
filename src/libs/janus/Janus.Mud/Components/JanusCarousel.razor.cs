using Dtoriki.Blazor.Localization;
using Janus.Mud.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Janus.Mud.Components;

/// <summary>
/// Карусель карточек со вкладками: выбранная карточка стоит в центре, соседние видны по бокам чуть позади неё.
/// </summary>
/// <remarks>
/// Карточку выбирают вкладкой, стрелками по бокам, нажатием на соседнюю, клавишами со стрелками на вкладках, движением пальца в сторону
/// или горизонтальной прокруткой. Обычная прокрутка листает страницу.
/// Введённое в невыбранных карточках сохраняется. Единственная карточка выводится без вкладок.
/// </remarks>
/// <typeparam name="TItem">Тип элемента, для которого выводится карточка.</typeparam>
public partial class JanusCarousel<TItem> : LocalizedComponentBase<JanusMudTexts>
    where TItem : notnull
{
    private const string MODULE_PATH = "./_content/Janus.Mud/janus-carousel.js";

    // Более короткое движение пальца — нажатие или прокрутка.
    private const double SWIPE_DISTANCE = 60;

    private readonly string _id = $"janus-carousel-{Guid.NewGuid():N}";
    private ElementReference _root;
    private ElementReference[] _tabs = [];
    private TouchPoint? _touch;
    private IJSObjectReference? _module;
    private IJSObjectReference? _wheel;
    private bool _isDisposed;

    private int Current => Math.Clamp(SelectedIndex, 0, Math.Max(Items.Count - 1, 0));

    /// <summary>
    /// Возвращает или задаёт среду выполнения JavaScript.
    /// </summary>
    [Inject]
    private IJSRuntime JsRuntime { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт журнал.
    /// </summary>
    [Inject]
    private ILogger<JanusCarousel<TItem>> Logger { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт элементы, для каждого из которых выводится карточка. Элементы не повторяются.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт содержимое вкладки.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<TItem> TabContent { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт содержимое карточки: один элемент разметки.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<TItem> ChildContent { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт доступное имя набора вкладок.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт номер выбранной карточки, начиная с нуля.
    /// </summary>
    [Parameter]
    public int SelectedIndex { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора карточки.
    /// </summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт проверку, нужно ли отметить вкладку: в её карточке есть ошибка. <see langword="null"/> не отмечает ничего.
    /// </summary>
    [Parameter]
    public Func<TItem, bool>? IsInvalid { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusCarousel{TItem}"/>.
    /// </summary>
    public JanusCarousel()
    {
    }

    /// <summary>
    /// Перестаёт следить за прокруткой и освобождает модуль JavaScript.
    /// </summary>
    /// <returns>Задача освобождения ресурсов.</returns>
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        _isDisposed = true;

        await ReleaseAsync();
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (_tabs.Length != Items.Count)
        {
            _tabs = new ElementReference[Items.Count];
        }
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module = await JsRuntime.InvokeAsync<IJSObjectReference>("import", MODULE_PATH);

            if (!_isDisposed)
            {
                _wheel = await _module.InvokeAsync<IJSObjectReference>("start", _root);
            }

            // Пока модуль загружался, карусель могли убрать.
            if (_isDisposed)
            {
                await ReleaseAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // Страницу закрыли раньше, чем загрузился модуль.
        }
        catch (JSException exception)
        {
            Logger.LogWarning(exception, "Не удалось включить горизонтальную прокрутку карусели.");
        }
    }

    private async Task ReleaseAsync()
    {
        try
        {
            if (_wheel is not null)
            {
                await _wheel.InvokeVoidAsync("dispose");
                await _wheel.DisposeAsync();
            }

            if (_module is not null)
            {
                await _module.DisposeAsync();
            }
        }
        catch (JSDisconnectedException)
        {
            // Страница уже закрыта, и следить за прокруткой некому.
        }
    }

    private async Task SelectAsync(int index)
    {
        if (index >= 0 && index < Items.Count && index != Current)
        {
            await SelectedIndexChanged.InvokeAsync(index);
        }
    }

    private async Task OnKeyDownAsync(KeyboardEventArgs args)
    {
        int index = args.Key switch
        {
            "ArrowLeft" => Current - 1,
            "ArrowRight" => Current + 1,
            "Home" => 0,
            "End" => Items.Count - 1,
            _ => Current,
        };

        if (index >= 0 && index < Items.Count && index != Current)
        {
            await SelectAsync(index);
            await _tabs[index].FocusAsync();
        }
    }

    private void OnTouchStart(TouchEventArgs args)
    {
        _touch = args.Touches.Length == 1 ? args.Touches[0] : null;
    }

    private async Task OnTouchEndAsync(TouchEventArgs args)
    {
        if (_touch is null || args.ChangedTouches.Length == 0)
        {
            return;
        }

        double shift = args.ChangedTouches[0].ClientX - _touch.ClientX;
        double scroll = args.ChangedTouches[0].ClientY - _touch.ClientY;
        _touch = null;

        if (Math.Abs(shift) >= SWIPE_DISTANCE && Math.Abs(shift) > 2 * Math.Abs(scroll))
        {
            await SelectAsync(Current - Math.Sign(shift));
        }
    }

    private string GetPosition(int index)
    {
        return (index - Current) switch
        {
            0 => "current",
            -1 => "previous",
            1 => "next",
            < 0 => "before",
            _ => "after",
        };
    }

    private string GetTabId(int index)
    {
        return $"{_id}-tab-{index}";
    }

    private string GetSlideId(int index)
    {
        return $"{_id}-slide-{index}";
    }
}
