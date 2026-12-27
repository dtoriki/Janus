using Janus.Api.Statements;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Janus.Api.Services;

/*
 * Выбирает категории операциям выписки. Сначала — своя, которую пользователь дал последней операции с тем же названием,
 * затем, если пользователь это разрешил, — категория банка.
 */
internal sealed class CategoryPicker
{
    private readonly JanusBudgetContext _context;
    private readonly Guid _userId;
    private readonly bool _useBankCategories;
    private readonly Dictionary<(OperationKind Kind, string Title), Guid> _byTitle = [];
    private readonly Dictionary<(OperationKind Kind, string Name), Guid> _byName = [];

    private CategoryPicker(JanusBudgetContext context, Guid userId, bool useBankCategories)
    {
        _context = context;
        _userId = userId;
        _useBankCategories = useBankCategories;
    }

    public static async Task<CategoryPicker> CreateAsync(
        JanusBudgetContext context,
        Guid userId,
        bool useBankCategories,
        CancellationToken cancellationToken)
    {
        CategoryPicker picker = new(context, userId, useBankCategories);

        // Поздние операции идут последними и заменяют ранние.
        var titles = context.Operations
            .Where(operation => operation.UserId == userId && operation.CategoryId != null && operation.Title != null)
            .OrderBy(operation => operation.Date)
            .ThenBy(operation => operation.CreatedAtUtc)
            .ThenBy(operation => operation.Id)
            .Select(operation => new { operation.Kind, operation.Title, operation.CategoryId })
            .AsAsyncEnumerable();
        await foreach (var operation in titles.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            picker._byTitle[(operation.Kind, Normalize(operation.Title!))] = operation.CategoryId!.Value;
        }

        IAsyncEnumerable<CategoryEntity> categories = context.Categories
            .AsNoTracking()
            .Where(category => category.UserId == userId)
            .AsAsyncEnumerable();
        await foreach (CategoryEntity category in categories.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            picker._byName[(category.Kind, Normalize(category.Name))] = category.Id;
        }

        return picker;
    }

    public Guid? Pick(StatementOperation operation)
    {
        return operation.Title is not null && _byTitle.TryGetValue((operation.Kind, Normalize(operation.Title)), out Guid id)
            ? id
            : PickFromBank(operation);
    }

    // Возвращает null, если пользователь не разрешил категории банка или банк категорию не назвал.
    public Guid? PickFromBank(StatementOperation operation)
    {
        if (!_useBankCategories || operation.Category is null)
        {
            return null;
        }

        string name = operation.Category.Length > BudgetLimits.CATEGORY_NAME_MAX_LENGTH
            ? operation.Category[..BudgetLimits.CATEGORY_NAME_MAX_LENGTH].TrimEnd()
            : operation.Category;
        (OperationKind, string) key = (operation.Kind, Normalize(name));

        if (!_byName.TryGetValue(key, out Guid id))
        {
            id = Guid.CreateVersion7();
            _context.Categories.Add(new CategoryEntity() { Id = id, UserId = _userId, Kind = operation.Kind, Name = name });
            _byName[key] = id;
        }

        return id;
    }

    // Регистр в названиях не важен.
    private static string Normalize(string text)
    {
        return text.ToUpperInvariant();
    }
}
