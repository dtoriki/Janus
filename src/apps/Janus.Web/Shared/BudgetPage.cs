using System.Text.Json;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Web.Resources;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Janus.Web.Shared;

/// <summary>
/// Базовый класс страниц бюджета с окнами: сохраняет изменения и обновляет страницу под окном.
/// </summary>
public abstract class BudgetPage : LocalizedComponentBase<WebTexts>
{
    [Inject]
    private protected BudgetClient Client { get; set; } = default!;

    /// <summary>
    /// Возвращает параметры окон.
    /// </summary>
    protected static DialogOptions WindowOptions { get; } = new() { MaxWidth = MaxWidth.ExtraSmall, FullWidth = true, CloseOnEscapeKey = true };

    /// <summary>
    /// Возвращает или задаёт службу окон.
    /// </summary>
    [Inject]
    protected IDialogService Dialogs { get; set; } = default!;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="BudgetPage"/>.
    /// </summary>
    protected BudgetPage()
    {
    }

    /// <summary>
    /// Загружает данные страницы.
    /// </summary>
    /// <returns>Задача, которая завершается вместе с загрузкой.</returns>
    protected abstract Task LoadAsync();

    /// <summary>
    /// Выполняет изменение и после успеха загружает страницу заново.
    /// </summary>
    /// <param name="change">Изменение. Возвращает причину отказа либо <see langword="null"/> при успехе.</param>
    /// <returns>Причина отказа для окна либо <see langword="null"/> при успехе.</returns>
    protected async Task<string?> ChangeAsync(Func<Task<string?>> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        string? failure = await TryAsync(change);

        if (failure is null)
        {
            await LoadAsync();
            StateHasChanged();
        }

        return failure;
    }

    /// <summary>
    /// Выполняет изменение и заменяет ошибку связи текстом для пользователя.
    /// </summary>
    /// <param name="change">Изменение. Возвращает причину отказа либо <see langword="null"/> при успехе.</param>
    /// <returns>Причина отказа либо <see langword="null"/> при успехе.</returns>
    protected async Task<string?> TryAsync(Func<Task<string?>> change)
    {
        ArgumentNullException.ThrowIfNull(change);

        try
        {
            return await change();
        }
        catch (AccessTokenNotAvailableException exception)
        {
            exception.Redirect();

            return Localizer[WebTexts.SAVE_FAILED];
        }
        catch (HttpRequestException)
        {
            return Localizer[WebTexts.SAVE_FAILED];
        }
    }

    /// <summary>
    /// Открывает окно новой или существующей операции.
    /// </summary>
    /// <param name="operation">Операция либо <see langword="null"/> для новой.</param>
    /// <param name="accounts">Все счета пользователя. Закрытые предлагаются, только если операция уже относится к ним.</param>
    /// <param name="categories">Категории пользователя.</param>
    /// <param name="mccs">Справочник MCC.</param>
    /// <param name="today">Сегодняшний день пользователя.</param>
    /// <param name="accountId">Счёт, выбранный в новой операции, либо <see langword="null"/>.</param>
    /// <returns>Задача, которая завершается с открытием окна.</returns>
    protected async Task ShowOperationAsync(
        OperationDetails? operation,
        IReadOnlyList<AccountDetails> accounts,
        IReadOnlyList<CategoryDetails> categories,
        IReadOnlyList<MccDetails> mccs,
        DateOnly today,
        Guid? accountId = null)
    {
        AccountDetails[] choices = accounts
            .Where(account => !account.IsClosed || account.Id == operation?.AccountId || account.Id == operation?.TargetAccountId)
            .ToArray();
        DialogParameters<OperationDialog> parameters = new()
        {
            { dialog => dialog.Accounts, choices },
            { dialog => dialog.AccountId, accountId },
            { dialog => dialog.Categories, categories },
            { dialog => dialog.Mccs, mccs },
            { dialog => dialog.Today, today },
            { dialog => dialog.Operation, operation },
            { dialog => dialog.OnFindCategory, FindCategoryAsync },
            { dialog => dialog.OnCountSameTitle, (kind, title) => CountSameTitleAsync(kind, title, operation?.Id) },
            { dialog => dialog.OnSave, request => ChangeAsync(() => Client.SaveOperationAsync(operation?.Id, request)) },
        };

        if (operation is not null)
        {
            parameters.Add(dialog => dialog.OnDelete, () => ChangeAsync(() => Client.DeleteOperationAsync(operation.Id)));
        }

        await Dialogs.ShowAsync<OperationDialog>(null, parameters, WindowOptions);
    }

    /// <summary>
    /// Отбирает счета для списков: открытые и закрытые, на которых снова есть деньги.
    /// </summary>
    /// <param name="accounts">Все счета пользователя.</param>
    /// <returns>Счета в прежнем порядке.</returns>
    protected static AccountDetails[] SelectVisible(IReadOnlyList<AccountDetails> accounts)
    {
        return accounts.Where(account => !account.IsClosed || account.Balance != 0).ToArray();
    }

    // Подсказка необязательна: без неё пользователь выберет категорию сам.
    private async Task<string?> FindCategoryAsync(OperationKind kind, string mcc)
    {
        try
        {
            return (await Client.FindCategoryByMccAsync(kind, mcc, CancellationToken.None))?.Name;
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
    }

    // Без этих чисел окно не предложит изменить остальные операции, но саму операцию сохранит.
    private async Task<IReadOnlyList<SameTitleCount>> CountSameTitleAsync(OperationKind kind, string title, Guid? exceptId)
    {
        try
        {
            return await Client.GetSameTitleCountsAsync(kind, title, exceptId, CancellationToken.None).ToArrayAsync();
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            return [];
        }
    }
}
