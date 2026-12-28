using System.Text.Json;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Web.Resources;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Shared;

/// <summary>
/// Раздел страницы со списком операций. Кнопка с лупой открывает поиск, и найденное заменяет список.
/// </summary>
public partial class OperationSection : LocalizedComponentBase<WebTexts>, IDisposable
{
    private const int PAGE_SIZE = 20;

    private CancellationTokenSource _searching = new();
    private IReadOnlyList<AccountDetails> _searchedAccounts = [];
    private string _text = string.Empty;
    private OperationSearchResult? _result;
    private bool _isOpen;
    private bool _isBusy;
    private bool _isFailed;

    private string ButtonLabel => Localizer[_isOpen ? WebTexts.SEARCH_CLOSE : WebTexts.SEARCH_TITLE];

    [Inject]
    private BudgetClient Client { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт заголовок раздела, пока поиск закрыт.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт счета, чьи названия выводятся рядом с операциями. Новый список счетов означает, что данные страницы загружены заново.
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
    /// Возвращает или задаёт обработчик нажатия на найденную операцию.
    /// </summary>
    [Parameter]
    public EventCallback<OperationDetails> OnSelect { get; set; }

    /// <summary>
    /// Возвращает или задаёт список операций, который виден без поиска.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationSection"/>.
    /// </summary>
    public OperationSection()
    {
    }

    /// <summary>
    /// Отменяет незавершённый поиск.
    /// </summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _searching.Cancel();
        _searching.Dispose();
    }

    /// <inheritdoc/>
    // После изменения операции страница загружает данные заново. Найденное тоже обновляется, открытые части остаются открытыми.
    protected override async Task OnParametersSetAsync()
    {
        if (ReferenceEquals(_searchedAccounts, Accounts))
        {
            return;
        }

        _searchedAccounts = Accounts;

        if (_text.Length > 0)
        {
            await FindAsync(Math.Clamp(_result?.Operations.Count ?? 0, PAGE_SIZE, BudgetLimits.OPERATIONS_PAGE_MAX_SIZE));
        }
    }

    private Task ToggleAsync()
    {
        _isOpen = !_isOpen;

        return SearchAsync(string.Empty);
    }

    private Task SearchAsync(string? text)
    {
        _text = text?.Trim() ?? string.Empty;

        return FindAsync(PAGE_SIZE);
    }

    private Task LoadMoreAsync()
    {
        return FindAsync(PAGE_SIZE, _result?.Operations.ToArray() ?? []);
    }

    // Новый запрос отменяет предыдущий: ответ на прежний текст не должен заменить нынешний.
    private async Task FindAsync(int limit, params OperationDetails[] shown)
    {
        await _searching.CancelAsync();
        _searching.Dispose();
        _searching = new CancellationTokenSource();
        CancellationToken cancellationToken = _searching.Token;
        _isBusy = _text.Length > 0;
        _isFailed = false;

        if (!_isBusy)
        {
            _result = null;

            return;
        }

        try
        {
            OperationSearchResult next = await Client.SearchOperationsAsync(_text, shown.Length, limit, cancellationToken);

            // Если операции добавили в другой вкладке, части могут пересечься.
            _result = next with { Operations = [.. shown.UnionBy(next.Operations, operation => operation.Id)] };
            _isBusy = false;
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Пользователь уже ввёл другой текст, закрыл поиск или ушёл со страницы.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            _isFailed = true;
            _isBusy = false;
        }
    }
}
