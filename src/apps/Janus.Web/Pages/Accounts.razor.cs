using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Web.Shared;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Pages;

/// <summary>
/// Раздел «Счета»: общий остаток, открытые и закрытые счета.
/// </summary>
public partial class Accounts : BudgetPage
{
    private AccountDetails[]? _accounts;
    private DateOnly _today;
    private bool _isFailed;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private TimeProvider TimeProvider { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="Accounts"/>.
    /// </summary>
    public Accounts()
    {
    }

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        return LoadAsync();
    }

    /// <inheritdoc/>
    protected override async Task LoadAsync()
    {
        try
        {
            _today = DateOnly.FromDateTime(TimeProvider.GetLocalNow().DateTime);
            // Общий остаток нужен вместе со списком, поэтому страница ждёт все счета.
            _accounts = await Client.GetAccountsAsync(_today, CancellationToken.None).ToArrayAsync();
            _isFailed = false;
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            _isFailed = true;
        }
    }

    private void OpenAccount(AccountDetails account)
    {
        Navigation.NavigateTo($"accounts/{account.Id}");
    }
}
