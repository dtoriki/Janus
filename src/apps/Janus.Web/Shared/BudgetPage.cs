using System.Text.Json;
using Dtoriki.Blazor.Localization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud;
using Janus.Budget.Mud.Components;
using Janus.Mud;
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
    /// Возвращает или задаёт маску чувствительных данных.
    /// </summary>
    [CascadingParameter]
    protected JanusMask Mask { get; set; } = JanusMask.Visible;

    /// <summary>
    /// Возвращает вывод сумм, который учитывает маску.
    /// </summary>
    protected MoneyText MoneyText => new(Mask);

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
    /// Выполняет изменение и заменяет ошибку связи и истёкшее время ожидания текстом для пользователя.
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
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // Изменение никто не отменяет, поэтому отмена означает, что истекло время ожидания ответа.
            return Localizer[WebTexts.SAVE_FAILED];
        }
    }

    /// <summary>
    /// Открывает окно новой операции или всё, что известно о существующей. Правка открывается в том же окне.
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
        if (operation is null)
        {
            DialogParameters<OperationDialog> newParameters = new()
            {
                { dialog => dialog.Options, CreateFormOptions(null, accounts, categories, mccs, today, accountId, null) },
            };

            await Dialogs.ShowAsync<OperationDialog>(null, newParameters, WindowOptions);

            return;
        }

        DialogParameters<OperationCardDialog> parameters = new()
        {
            { dialog => dialog.Operation, operation },
            { dialog => dialog.Accounts, accounts },
            { dialog => dialog.Mccs, mccs },
            { dialog => dialog.OnLoad, () => FindCardAsync(operation.Id) },
            { dialog => dialog.OnEdit, (current, contractAccountId) => CreateFormOptions(current, accounts, categories, mccs, today, accountId, contractAccountId) },
            { dialog => dialog.OnSave, request => ChangeAsync(() => Client.SaveOperationAsync(operation.Id, request)) },
        };

        await Dialogs.ShowAsync<OperationCardDialog>(null, parameters, WindowOptions);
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

    // Закрытые счета предлагаются, только если операция уже относится к ним.
    private OperationFormOptions CreateFormOptions(
        OperationDetails? operation,
        IReadOnlyList<AccountDetails> accounts,
        IReadOnlyList<CategoryDetails> categories,
        IReadOnlyList<MccDetails> mccs,
        DateOnly today,
        Guid? accountId,
        Guid? contractAccountId)
    {
        AccountDetails[] choices = accounts
            .Where(account => !account.IsClosed || account.Id == operation?.AccountId || account.Id == operation?.TargetAccountId)
            .ToArray();

        // У перевода второй счёт уже известен, а у операции без названия похожих нет.
        bool hasSameTransfers = operation is { Kind: not OperationKind.Transfer, ExternalAccountNumber: null, Title: not null };

        return new OperationFormOptions()
        {
            Accounts = choices,
            AccountId = accountId,
            ContractAccountId = contractAccountId,
            Categories = categories,
            Mccs = mccs,
            Today = today,
            Operation = operation,
            OnFindCategory = FindCategoryAsync,
            OnCountSameTitle = (kind, title) => CountSameTitleAsync(kind, title, operation?.Id),
            OnCountSameTransfers = hasSameTransfers ? () => CountSameTransfersAsync(operation!) : null,
            OnSave = request => ChangeAsync(() => Client.SaveOperationAsync(operation?.Id, request)),
            OnDelete = operation is null ? null : () => ChangeAsync(() => Client.DeleteOperationAsync(operation.Id)),
        };
    }

    // Без этих данных окно покажет то, что известно из списка.
    private async Task<OperationCard?> FindCardAsync(Guid id)
    {
        try
        {
            return await Client.GetOperationCardAsync(id, CancellationToken.None);
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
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

    private async Task<int> CountSameTransfersAsync(OperationDetails operation)
    {
        IReadOnlyList<SameTitleCount> counts = await CountSameTitleAsync(operation.Kind, operation.Title!, operation.Id, operation.AccountId);

        return counts.Sum(count => count.Count);
    }

    // Без этих чисел окно не предложит изменить остальные операции, но саму операцию сохранит.
    private async Task<IReadOnlyList<SameTitleCount>> CountSameTitleAsync(OperationKind kind, string title, Guid? exceptId, Guid? accountId = null)
    {
        try
        {
            return await Client.GetSameTitleCountsAsync(kind, title, exceptId, CancellationToken.None, accountId).ToArrayAsync();
        }
        catch (Exception exception) when (exception is AccessTokenNotAvailableException or HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            return [];
        }
    }
}
