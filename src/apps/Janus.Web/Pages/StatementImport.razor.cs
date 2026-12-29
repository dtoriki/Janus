using System.Text.Json;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Web.Resources;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Pages;

/// <summary>
/// Страница загрузки операций из выписки Альфа-Банка.
/// </summary>
public partial class StatementImport : LocalizedComponentBase<WebTexts>
{
    private AccountDetails[]? _accounts;
    private DateOnly _today;
    private bool _isFailed;

    [Inject]
    private BudgetClient Client { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private TimeProvider TimeProvider { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="StatementImport"/>.
    /// </summary>
    public StatementImport()
    {
    }

    /// <inheritdoc/>
    protected override Task OnInitializedAsync()
    {
        return LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            _today = DateOnly.FromDateTime(TimeProvider.GetLocalNow().DateTime);
            _accounts = await Client.GetAccountsAsync(_today, CancellationToken.None).ToArrayAsync();
            _isFailed = false;
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException)
        {
            _isFailed = true;
        }
    }

    private Task<(StatementPreview? Preview, string? Failure)> PreviewAsync(PreviewStatementRequest request)
    {
        return SendAsync(() => Client.PreviewStatementAsync(request));
    }

    private async Task<(ImportResult? Result, string? Failure)> ImportAsync(ImportStatementRequest request)
    {
        (ImportResult? Result, string? Failure) response = await SendAsync(() => Client.ImportStatementAsync(request));

        // Новый счёт должен быть в списке, если пользователь загрузит ещё один файл.
        // Действие вызывает форма, поэтому сама страница после него заново не выводится.
        if (response.Result is not null)
        {
            await LoadAsync();
            StateHasChanged();
        }

        return response;
    }

    private async Task<(TResult? Result, string? Failure)> SendAsync<TResult>(Func<Task<(TResult? Result, string? Failure)>> send)
        where TResult : class
    {
        try
        {
            return await send();
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();

            return (null, Localizer[WebTexts.SAVE_FAILED]);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or JsonException or TaskCanceledException)
        {
            return (null, Localizer[WebTexts.SAVE_FAILED]);
        }
    }
}
