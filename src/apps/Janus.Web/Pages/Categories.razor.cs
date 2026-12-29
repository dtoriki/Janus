using System.Text.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Web.Resources;
using Janus.Web.Shared;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using MudBlazor;

namespace Janus.Web.Pages;

/// <summary>
/// Страница категорий: пользователь создаёт, переименовывает и удаляет их сам.
/// </summary>
public partial class Categories : BudgetPage
{
    private static readonly (OperationKind Kind, string Key)[] _sections =
    [
        (OperationKind.Expense, WebTexts.EXPENSE_CATEGORIES),
        (OperationKind.Income, WebTexts.INCOME_CATEGORIES),
    ];

    private CategoryDetails[]? _categories;
    private bool _isFailed;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="Categories"/>.
    /// </summary>
    public Categories()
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
            _categories = await Client.GetCategoriesAsync(CancellationToken.None).ToArrayAsync();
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

    private async Task EditAsync(OperationKind kind, CategoryDetails? category)
    {
        DialogParameters<CategoryDialog> parameters = new()
        {
            { dialog => dialog.Kind, kind },
            { dialog => dialog.Category, category },
            { dialog => dialog.OnSave, request => ChangeAsync(() => Client.SaveCategoryAsync(category?.Id, request)) },
        };

        if (category is not null)
        {
            parameters.Add(dialog => dialog.OnDelete, () => ChangeAsync(() => Client.DeleteCategoryAsync(category.Id)));
        }

        await Dialogs.ShowAsync<CategoryDialog>(null, parameters, WindowOptions);
    }
}
