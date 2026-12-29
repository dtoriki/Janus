using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Mud;
using Janus.Budget.Mud.Components;
using Janus.Web.Services;
using Janus.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Pages;

/// <summary>
/// Главная страница: деньги пользователя в виде «Поток» или «Время», счета и операции.
/// </summary>
public partial class Home : BudgetPage, IDisposable
{
    private const string ACCOUNTS_PATH = "accounts";
    private const string NEW_ACCOUNT_PATH = "accounts/new";
    private const string IMPORT_PATH = "import";

    private CancellationTokenSource _loading = new();
    private HomeView _view;
    private FlowGrouping _grouping;
    private DateOnly _today;
    private BudgetPeriod _period = BudgetPeriod.CurrentMonth;
    private BudgetPeriod _shownPeriod = BudgetPeriod.CurrentMonth;
    private AccountDetails[] _accounts = [];
    private CategoryDetails[] _categories = [];
    private MccDetails[] _mccs = [];
    private OperationDetails[] _operations = [];
    private FlowReport? _report;
    private DailyBalance[]? _balances;
    private OperationDetails[] _past = [];
    private OperationDetails[] _planned = [];
    private OperationDetails[] _timelineOperations = [];
    private bool _isFailed;
    private bool _isDisposed;

    [Inject]
    private HomeViewStorage ViewStorage { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private TimeProvider TimeProvider { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="Home"/>.
    /// </summary>
    public Home()
    {
    }

    /// <summary>
    /// Отменяет незавершённую загрузку.
    /// </summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _isDisposed = true;
        _loading.Cancel();
        _loading.Dispose();
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _view = await ViewStorage.ReadAsync();
        _grouping = await ViewStorage.ReadGroupingAsync();

        await LoadAsync();
    }

    /// <inheritdoc/>
    // Новая загрузка отменяет предыдущую: ответ на прежний выбор не должен заменить нынешний.
    protected override async Task LoadAsync()
    {
        // Изменение могло сохраниться, когда пользователь уже ушёл со страницы.
        if (_isDisposed)
        {
            return;
        }

        CancellationTokenSource previous = _loading;
        _loading = new CancellationTokenSource();
        CancellationToken cancellationToken = _loading.Token;
        await previous.CancelAsync();
        previous.Dispose();

        try
        {
            _today = DateOnly.FromDateTime(TimeProvider.GetLocalNow().DateTime);
            // Запросы идут одновременно, а страница меняется, когда готовы все: рисунку и спискам нужны полные данные.
            Task<AccountDetails[]> accounts = Client.GetAccountsAsync(_today, cancellationToken).ToArrayAsync(cancellationToken).AsTask();
            Task<CategoryDetails[]> categories = Client.GetCategoriesAsync(cancellationToken).ToArrayAsync(cancellationToken).AsTask();
            // Справочник одинаков для всех и не меняется, поэтому загружается один раз.
            Task<MccDetails[]> mccs = _mccs.Length > 0
                ? Task.FromResult(_mccs)
                : Client.GetMccsAsync(cancellationToken).ToArrayAsync(cancellationToken).AsTask();
            Task content = _view == HomeView.Flow ? LoadFlowAsync(cancellationToken) : LoadTimelineAsync(cancellationToken);

            await Task.WhenAll(accounts, categories, mccs, content);

            _accounts = await accounts;
            _categories = await categories;
            _mccs = await mccs;
            _isFailed = false;

            if (_accounts.Length == 0)
            {
                CreateAccount();
            }
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Пользователь уже выбрал другое или ушёл со страницы.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            _isFailed = true;
        }
    }

    private async Task LoadFlowAsync(CancellationToken cancellationToken)
    {
        BudgetPeriod period = _period;
        (DateOnly from, DateOnly to) = period.GetRange(_today);
        Task<FlowReport> report = Client.GetFlowAsync(from, to, cancellationToken);
        Task<OperationDetails[]> operations = Client.GetOperationsAsync(from, to, oldestFirst: false, cancellationToken).ToArrayAsync(cancellationToken).AsTask();

        await Task.WhenAll(report, operations);

        _report = await report;
        _operations = await operations;
        _shownPeriod = period;
    }

    private async Task LoadTimelineAsync(CancellationToken cancellationToken)
    {
        DateOnly from = _today.AddDays(-MoneyTimeline.DAYS_PER_SIDE);
        DateOnly to = _today.AddDays(MoneyTimeline.DAYS_PER_SIDE);
        Task<DailyBalance[]> balances = Client.GetBalancesAsync(from, to, cancellationToken).ToArrayAsync(cancellationToken).AsTask();
        Task<OperationDetails[]> past = Client.GetOperationsAsync(from, _today, oldestFirst: false, cancellationToken).ToArrayAsync(cancellationToken).AsTask();
        Task<OperationDetails[]> planned = Client.GetOperationsAsync(_today.AddDays(1), DateOnly.MaxValue, oldestFirst: true, cancellationToken).ToArrayAsync(cancellationToken).AsTask();

        await Task.WhenAll(balances, past, planned);

        _balances = await balances;
        _past = await past;
        _planned = await planned;
        _timelineOperations = [.. _past, .. _planned];
    }

    private async Task SelectViewAsync(HomeView view)
    {
        _view = view;

        await Task.WhenAll(ViewStorage.SaveAsync(view), LoadAsync());
    }

    // Отчёт содержит суммы по всем признакам, поэтому загружать его заново не нужно.
    private async Task SelectGroupingAsync(FlowGrouping grouping)
    {
        _grouping = grouping;

        await ViewStorage.SaveGroupingAsync(grouping);
    }

    private async Task SelectPeriodAsync(BudgetPeriod period)
    {
        _period = period;

        await LoadAsync();
    }

    private void CreateAccount()
    {
        Navigation.NavigateTo(NEW_ACCOUNT_PATH);
    }

    private void OpenImport()
    {
        Navigation.NavigateTo(IMPORT_PATH);
    }

    private void OpenAccount(AccountDetails account)
    {
        Navigation.NavigateTo($"{ACCOUNTS_PATH}/{account.Id}");
    }

    private Task EditOperationAsync(OperationDetails? operation)
    {
        return ShowOperationAsync(operation, _accounts, _categories, _mccs, _today);
    }
}
