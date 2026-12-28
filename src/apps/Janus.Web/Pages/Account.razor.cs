using System.Net;
using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Mud;
using Janus.Budget.Mud.Components;
using Janus.Web.Services;
using Janus.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Janus.Web.Pages;

/// <summary>
/// Страница счёта: условия кредита, остаток по дням, итоги периода, категории и операции. Отсюда же счёт настраивают и закрывают.
/// </summary>
public partial class Account : BudgetPage, IDisposable
{
    private const string ACCOUNTS_PATH = "accounts";

    private CancellationTokenSource _loading = new();
    private FlowGrouping _grouping;
    private DateOnly _today;
    private BudgetPeriod _period = BudgetPeriod.CurrentMonth;
    private BudgetPeriod _shownPeriod = BudgetPeriod.CurrentMonth;
    private AccountDetails? _account;
    private AccountDetails[] _accounts = [];
    private CategoryDetails[] _categories = [];
    private MccDetails[] _mccs = [];
    private AccountReport? _report;
    private DailyBalance[] _balances = [];
    private OperationDetails[] _operations = [];
    private OperationDetails[] _planned = [];
    private OperationDetails[] _timelineOperations = [];
    private string? _failure;
    private bool _isFailed;
    private bool _isMissing;

    [Inject]
    private HomeViewStorage ViewStorage { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private TimeProvider TimeProvider { get; set; } = default!;

    /// <summary>
    /// Возвращает или задаёт идентификатор счёта из адреса страницы.
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="Account"/>.
    /// </summary>
    public Account()
    {
    }

    /// <summary>
    /// Отменяет незавершённую загрузку.
    /// </summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _loading.Cancel();
        _loading.Dispose();
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _grouping = await ViewStorage.ReadGroupingAsync();

        await LoadAsync();
    }

    /// <inheritdoc/>
    // Новая загрузка отменяет предыдущую: ответ на прежний выбор не должен заменить нынешний.
    protected override async Task LoadAsync()
    {
        await _loading.CancelAsync();
        _loading.Dispose();
        _loading = new CancellationTokenSource();
        CancellationToken cancellationToken = _loading.Token;

        try
        {
            _today = DateOnly.FromDateTime(TimeProvider.GetLocalNow().DateTime);
            BudgetPeriod period = _period;
            (DateOnly from, DateOnly to) = period.GetRange(_today);
            DateOnly chartFrom = _today.AddDays(-MoneyTimeline.DAYS_PER_SIDE);

            // Запросы идут одновременно, а страница меняется, когда готовы все: рисунку и итогам нужны полные данные.
            Task<AccountReport> report = Client.GetAccountReportAsync(Id, from, to, cancellationToken);
            Task<AccountDetails[]> accounts = ReadAsync(Client.GetAccountsAsync(_today, cancellationToken));
            Task<CategoryDetails[]> categories = ReadAsync(Client.GetCategoriesAsync(cancellationToken));
            // Справочник одинаков для всех и не меняется, поэтому загружается один раз.
            Task<MccDetails[]> mccs = _mccs.Length > 0 ? Task.FromResult(_mccs) : ReadAsync(Client.GetMccsAsync(cancellationToken));
            Task<DailyBalance[]> balances = ReadAsync(
                Client.GetBalancesAsync(chartFrom, _today.AddDays(MoneyTimeline.DAYS_PER_SIDE), cancellationToken, Id));
            Task<OperationDetails[]> operations = ReadAsync(Client.GetOperationsAsync(from, to, oldestFirst: false, cancellationToken, Id));
            Task<OperationDetails[]> recent = ReadAsync(Client.GetOperationsAsync(chartFrom, _today, oldestFirst: false, cancellationToken, Id));
            Task<OperationDetails[]> planned = ReadAsync(
                Client.GetOperationsAsync(_today.AddDays(1), DateOnly.MaxValue, oldestFirst: true, cancellationToken, Id));

            await Task.WhenAll(report, accounts, categories, mccs, balances, operations, recent, planned);

            _report = await report;
            _accounts = await accounts;
            _account = _accounts.FirstOrDefault(account => account.Id == Id);
            _isMissing = _account is null;
            _categories = await categories;
            _mccs = await mccs;
            _balances = await balances;
            _operations = await operations;
            _planned = await planned;
            _timelineOperations = [.. await recent, .. _planned];
            _shownPeriod = period;
            _isFailed = false;

            Task<TItem[]> ReadAsync<TItem>(IAsyncEnumerable<TItem> items)
            {
                return items.ToArrayAsync(cancellationToken).AsTask();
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
        catch (HttpRequestException exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            _isMissing = true;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            _isFailed = true;
        }
    }

    private async Task SelectPeriodAsync(BudgetPeriod period)
    {
        _period = period;

        await LoadAsync();
    }

    // Отчёт уже содержит все группировки, поэтому загружать его заново не нужно.
    private async Task SelectGroupingAsync(FlowGrouping grouping)
    {
        _grouping = grouping;

        await ViewStorage.SaveGroupingAsync(grouping);
    }

    private Task EditOperationAsync(OperationDetails? operation)
    {
        return ShowOperationAsync(operation, _accounts, _categories, _mccs, _today, Id);
    }

    private async Task EditAccountAsync()
    {
        DialogParameters<AccountDialog> parameters = new()
        {
            { dialog => dialog.Account, _account! },
            { dialog => dialog.Today, _today },
            { dialog => dialog.OnSave, request => ChangeAsync(() => Client.SaveAccountAsync(Id, request)) },
            { dialog => dialog.OnDelete, DeleteAsync },
        };

        if (!_account!.IsClosed)
        {
            parameters.Add(dialog => dialog.OnClose, () => ChangeAsync(() => Client.CloseAccountAsync(Id, _today)));
        }

        await Dialogs.ShowAsync<AccountDialog>(null, parameters, WindowOptions);
    }

    private async Task ReopenAsync()
    {
        _failure = await ChangeAsync(() => Client.ReopenAccountAsync(Id));
    }

    // Страницы удалённого счёта больше нет, поэтому вместо неё открывается список.
    private async Task<string?> DeleteAsync()
    {
        string? failure = await TryAsync(() => Client.DeleteAccountAsync(Id));

        if (failure is null)
        {
            Navigation.NavigateTo(ACCOUNTS_PATH, replace: true);
        }

        return failure;
    }
}
