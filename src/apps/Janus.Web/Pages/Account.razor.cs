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
/// Страница счёта: условия кредита или бумаги брокерского счёта, остаток по дням, итоги периода, категории и операции. Отсюда же счёт настраивают и закрывают.
/// </summary>
public partial class Account : BudgetPage, IDisposable
{
    private const string ACCOUNTS_PATH = "accounts";

    private static readonly TimeSpan _refreshPeriod = TimeSpan.FromMinutes(1);

    private readonly CancellationTokenSource _refreshing = new();
    private CancellationTokenSource _loading = new();
    private FlowGrouping _grouping;
    private BrokerageView _view;
    private Guid _securityId;
    private SecurityCandle[]? _candles;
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
    private HoldingDetails[] _holdings = [];
    private TradeDetails[] _trades = [];
    private AccountValue[] _values = [];
    private string? _failure;
    private bool _isFailed;
    private bool _isMissing;
    private bool _isDisposed;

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
    /// Отменяет незавершённую загрузку и обновление цен.
    /// </summary>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _isDisposed = true;
        _refreshing.Cancel();
        _refreshing.Dispose();
        _loading.Cancel();
        _loading.Dispose();
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _grouping = await ViewStorage.ReadGroupingAsync();
        _view = await ViewStorage.ReadBrokerageAsync();

        await LoadAsync();

        if (!_isDisposed)
        {
            _ = RefreshPricesAsync(_refreshing.Token);
        }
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

            // Вид счёта становится известен вместе со счетами, а бумаги есть только у брокерского.
            AccountDetails? account = (await accounts).FirstOrDefault(account => account.Id == Id);
            if (account is BrokerageAccountDetails)
            {
                await LoadSecuritiesAsync(from, to, cancellationToken);
            }

            _report = await report;
            _accounts = await accounts;
            _account = account;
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

    private async Task LoadSecuritiesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        Task<HoldingDetails[]> holdings = Client.GetHoldingsAsync(Id, _today, cancellationToken).ToArrayAsync(cancellationToken).AsTask();
        Task<TradeDetails[]> trades = Client.GetTradesAsync(Id, cancellationToken).ToArrayAsync(cancellationToken).AsTask();
        Task<AccountValue[]> values = Client.GetAccountValuesAsync(Id, from, to, cancellationToken).ToArrayAsync(cancellationToken).AsTask();

        await Task.WhenAll(holdings, trades, values);

        _holdings = await holdings;
        _trades = await trades;
        _values = await values;

        await LoadCandlesAsync(from, to, cancellationToken);
    }

    // Цены по дням нужны только свечам. Если выбранной бумаги на счёте больше нет, показана первая.
    private async Task LoadCandlesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (_view != BrokerageView.Candles || _holdings.Length == 0)
        {
            return;
        }

        if (!_holdings.Any(holding => holding.Security.Id == _securityId))
        {
            _securityId = _holdings[0].Security.Id;
            _candles = null;
        }

        Guid securityId = _securityId;
        SecurityCandle[] candles = await Client.GetSecurityCandlesAsync(securityId, CandleChart.GetFirstDay(from, to), to, cancellationToken).ToArrayAsync(cancellationToken);

        // Пока цены загружались, пользователь мог выбрать другую бумагу.
        if (securityId == _securityId)
        {
            _candles = candles;
        }
    }

    // Цены меняются раз в минуту, поэтому стоимость на открытой странице обновляется сама.
    private async Task RefreshPricesAsync(CancellationToken cancellationToken)
    {
        using PeriodicTimer timer = new(_refreshPeriod, TimeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (_account is BrokerageAccountDetails && !_isFailed)
                {
                    await RefreshPricesOnceAsync(_loading.Token);
                    StateHasChanged();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Пользователь ушёл со страницы.
        }
    }

    // Неудача не видна: на странице остаются прежние цены со своим временем, а следующая попытка будет через минуту.
    private async Task RefreshPricesOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            (DateOnly from, DateOnly to) = _shownPeriod.GetRange(_today);
            Task<AccountDetails[]> accounts = Client.GetAccountsAsync(_today, cancellationToken).ToArrayAsync(cancellationToken).AsTask();

            await Task.WhenAll(accounts, LoadSecuritiesAsync(from, to, cancellationToken));

            _accounts = await accounts;
            _account = _accounts.FirstOrDefault(account => account.Id == Id) ?? _account;
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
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

    private async Task SelectViewAsync(BrokerageView view)
    {
        _view = view;

        await ViewStorage.SaveBrokerageAsync(view);
        await ShowCandlesAsync();
    }

    private async Task SelectSecurityAsync(Guid id)
    {
        _securityId = id;
        _candles = null;

        await ShowCandlesAsync();
    }

    private async Task ShowCandlesAsync()
    {
        // Пока выбор сохранялся, пользователь мог уйти со страницы.
        if (_isDisposed)
        {
            return;
        }

        CancellationToken cancellationToken = _loading.Token;

        try
        {
            (DateOnly from, DateOnly to) = _shownPeriod.GetRange(_today);

            await LoadCandlesAsync(from, to, cancellationToken);
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Началась загрузка всей страницы, цены придут вместе с ней.
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            _isFailed = true;
        }
    }

    private Task EditOperationAsync(OperationDetails? operation)
    {
        return ShowOperationAsync(operation, _accounts, _categories, _mccs, _today, Id);
    }

    private async Task EditTradeAsync(TradeDetails? trade, SecurityDetails? security = null)
    {
        DialogParameters<TradeDialog> parameters = new()
        {
            { dialog => dialog.AccountId, Id },
            { dialog => dialog.Trade, trade },
            { dialog => dialog.Security, security },
            { dialog => dialog.OwnSecurities, _holdings.Select(holding => holding.Security).ToArray() },
            { dialog => dialog.FreeMoney, _account!.Balance },
            { dialog => dialog.Today, _today },
            { dialog => dialog.OnSearch, FindSecuritiesAsync },
            { dialog => dialog.OnSave, request => ChangeAsync(() => Client.SaveTradeAsync(trade?.Id, request)) },
        };

        if (trade is not null)
        {
            parameters.Add(dialog => dialog.OnDelete, () => ChangeAsync(() => Client.DeleteTradeAsync(trade.Id)));
        }

        await Dialogs.ShowAsync<TradeDialog>(null, parameters, WindowOptions);
    }

    // Без связи список пуст, и пользователь попробует ещё раз.
    private async Task<IReadOnlyList<SecurityDetails>> FindSecuritiesAsync(string text, CancellationToken cancellationToken)
    {
        try
        {
            return await Client.SearchSecuritiesAsync(text, cancellationToken).ToArrayAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or IOException or JsonException)
        {
            return [];
        }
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
