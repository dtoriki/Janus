using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Microsoft.AspNetCore.Components;

namespace Janus.Budget.Mud.Components;

/// <summary>
/// Поиск операций: поле с текстом, итоги по найденным операциям и их список.
/// </summary>
public partial class OperationSearch : LocalizedComponentBase<BudgetMudTexts>
{
    private const int DEBOUNCE_MILLISECONDS = 300;

    private string Summary => BudgetLabels.GetSearchSummary(Localizer, Result);

    /// <summary>
    /// Возвращает или задаёт искомый текст.
    /// </summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик изменения текста. Он вызывается после паузы в наборе.
    /// </summary>
    [Parameter]
    public EventCallback<string> TextChanged { get; set; }

    /// <summary>
    /// Возвращает или задаёт найденное либо <see langword="null"/>, если текст не введён.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public OperationSearchResult? Result { get; set; }

    /// <summary>
    /// Возвращает или задаёт счета, чьи названия выводятся рядом с операциями.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public IReadOnlyList<AccountDetails> Accounts { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт справочник MCC, чьи названия выводятся рядом с операциями.
    /// </summary>
    [Parameter]
    public IReadOnlyList<MccDetails> Mccs { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт сегодняшний день пользователя.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public DateOnly Today { get; set; }

    /// <summary>
    /// Возвращает или задаёт признак того, что поиск ещё идёт.
    /// </summary>
    [Parameter]
    public bool IsBusy { get; set; }

    /// <summary>
    /// Возвращает или задаёт причину, по которой поиск не удался, либо <see langword="null"/>.
    /// </summary>
    [Parameter]
    public string? Failure { get; set; }

    /// <summary>
    /// Возвращает или задаёт содержимое, которое видно, пока текст не введён.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик нажатия на операцию.
    /// </summary>
    [Parameter]
    public EventCallback<OperationDetails> OnSelect { get; set; }

    /// <summary>
    /// Возвращает или задаёт обработчик запроса следующей части найденного.
    /// </summary>
    [Parameter]
    public EventCallback OnMore { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationSearch"/>.
    /// </summary>
    public OperationSearch()
    {
    }
}
