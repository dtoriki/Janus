using Janus.Budget.Mud;
using Microsoft.JSInterop;

namespace Janus.Web.Services;

// Хранит в браузере, как тему и язык, вид главной страницы, группировку, общую для неё и страницы счёта, и график брокерского счёта.
internal sealed class HomeViewStorage
{
    private const string VIEW_KEY = "janus-home-view";
    private const string GROUPING_KEY = "janus-home-grouping";
    private const string BROKERAGE_KEY = "janus-brokerage-view";

    private readonly IJSRuntime _jsRuntime;

    public HomeViewStorage(IJSRuntime jsRuntime)
    {
        ArgumentNullException.ThrowIfNull(jsRuntime);

        _jsRuntime = jsRuntime;
    }

    public Task<HomeView> ReadAsync()
    {
        return ReadAsync(VIEW_KEY, HomeView.Flow);
    }

    public Task SaveAsync(HomeView view)
    {
        return SaveAsync(VIEW_KEY, view);
    }

    public Task<FlowGrouping> ReadGroupingAsync()
    {
        return ReadAsync(GROUPING_KEY, FlowGrouping.Category);
    }

    public Task SaveGroupingAsync(FlowGrouping grouping)
    {
        return SaveAsync(GROUPING_KEY, grouping);
    }

    public Task<BrokerageView> ReadBrokerageAsync()
    {
        return ReadAsync(BROKERAGE_KEY, BrokerageView.Value);
    }

    public Task SaveBrokerageAsync(BrokerageView view)
    {
        return SaveAsync(BROKERAGE_KEY, view);
    }

    private async Task<TValue> ReadAsync<TValue>(string key, TValue defaultValue)
        where TValue : struct, Enum
    {
        try
        {
            string? text = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", key);

            return Enum.TryParse(text, ignoreCase: true, out TValue value) && Enum.IsDefined(value) ? value : defaultValue;
        }
        catch (JSException)
        {
            // Браузер запрещает данные сайтов: выбор действует до закрытия страницы.
            return defaultValue;
        }
    }

    private async Task SaveAsync<TValue>(string key, TValue value)
        where TValue : struct, Enum
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", key, value.ToString().ToLowerInvariant());
        }
        catch (JSException)
        {
            // Браузер запрещает данные сайтов: выбор действует до закрытия страницы.
        }
    }
}
