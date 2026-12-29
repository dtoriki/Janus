using Dtoriki.Blazor.Localization;
using Janus.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Mud.Components;

/// <summary>
/// Список, в котором открыта форма одного элемента: на широком экране она стоит справа от списка, на узком раскрыта под своей строкой.
/// </summary>
/// <remarks>
/// Ширина считается по месту, которое досталось компоненту, а не по окну.
/// Введённое в закрытых формах сохраняется. Единственный элемент выводится без списка, сразу формой.
/// </remarks>
/// <typeparam name="TItem">Тип элемента списка.</typeparam>
public partial class JanusDetailList<TItem> : LocalizedComponentBase<JanusMudTexts>
    where TItem : notnull
{
    private readonly string _id = $"janus-detail-list-{Guid.NewGuid():N}";
    private ElementReference[] _rows = [];
    private ElementReference[] _panels = [];
    private bool _isFocusNeeded;

    private int Current => Math.Clamp(SelectedIndex, 0, Math.Max(Items.Count - 1, 0));

    private bool HasRows => Items.Count > 1;

    /// <summary>
    /// Возвращает или задаёт элементы списка. Элементы не повторяются.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem> Items { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт содержимое строки списка. Строка — кнопка, поэтому других кнопок и полей в ней быть не должно.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<TItem> RowContent { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт заголовок формы. Он скрыт, когда форма раскрыта под строкой: элемент уже назван в ней.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<TItem> TitleContent { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт содержимое формы элемента.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public RenderFragment<TItem> ChildContent { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт общее для всех элементов содержимое, которое стоит под формой, а на узком экране — под списком.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterContent { get; set; }

    /// <summary>
    /// Возвращает или задаёт доступное имя списка.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт номер элемента с открытой формой, начиная с нуля.
    /// </summary>
    [Parameter]
    public int SelectedIndex { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик выбора элемента.
    /// </summary>
    [Parameter]
    public EventCallback<int> SelectedIndexChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт проверку, нужно ли отметить строку: в форме элемента есть ошибка. <see langword="null"/> не отмечает ничего.
    /// </summary>
    [Parameter]
    public Func<TItem, bool>? IsInvalid { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusDetailList{TItem}"/>.
    /// </summary>
    public JanusDetailList()
    {
    }

    /// <summary>
    /// После ближайшего вывода прокручивает страницу к выбранному элементу и переводит на него фокус.
    /// </summary>
    public void FocusSelected()
    {
        _isFocusNeeded = true;
        StateHasChanged();
    }

    /// <inheritdoc/>
    protected override void OnParametersSet()
    {
        if (_panels.Length != Items.Count)
        {
            _rows = new ElementReference[Items.Count];
            _panels = new ElementReference[Items.Count];
        }
    }

    /// <inheritdoc/>
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_isFocusNeeded || Items.Count == 0)
        {
            return;
        }

        _isFocusNeeded = false;
        await (HasRows ? _rows : _panels)[Current].FocusAsync();
    }

    // Форма над строкой закрывается, и строка может уйти за край экрана, поэтому страница прокручивается к ней.
    private async Task SelectAsync(int index)
    {
        if (index != Current)
        {
            _isFocusNeeded = true;
            await SelectedIndexChanged.InvokeAsync(index);
        }
    }

    private string GetItemClass(int index, bool isInvalid)
    {
        return "janus-detail-list__item"
            + (index == Current ? " janus-detail-list__item--open" : null)
            + (isInvalid ? " janus-detail-list__item--invalid" : null);
    }

    private string GetRowId(int index)
    {
        return $"{_id}-row-{index}";
    }

    private string GetPanelId(int index)
    {
        return $"{_id}-panel-{index}";
    }
}
