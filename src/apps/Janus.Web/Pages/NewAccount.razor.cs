using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Web.Resources;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Pages;

/// <summary>
/// Страница нового счёта. Её же видит пользователь, у которого счетов ещё нет.
/// </summary>
public partial class NewAccount : LocalizedComponentBase<WebTexts>
{
    private bool? _isFirst;
    private DateOnly _today;

    [Inject]
    private BudgetClient Client { get; set; } = default!;

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    [Inject]
    private TimeProvider TimeProvider { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="NewAccount"/>.
    /// </summary>
    public NewAccount()
    {
    }

    /// <inheritdoc/>
    protected override async Task OnInitializedAsync()
    {
        _today = DateOnly.FromDateTime(TimeProvider.GetLocalNow().DateTime);

        try
        {
            _isFirst = !await Client.GetAccountsAsync(_today, CancellationToken.None).AnyAsync();
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            // Об ошибке связи скажет сохранение, а форма одинакова для первого и следующих счетов.
            _isFirst = false;
        }
    }

    private async Task<string?> SaveAsync(SaveAccountRequest request)
    {
        try
        {
            return await Client.SaveAccountAsync(null, request);
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();

            return Localizer[WebTexts.SAVE_FAILED];
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // Сохранение никто не отменяет, поэтому отмена означает, что истекло время ожидания ответа.
            return Localizer[WebTexts.SAVE_FAILED];
        }
    }
}
