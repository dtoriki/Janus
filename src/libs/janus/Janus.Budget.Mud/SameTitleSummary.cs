using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

// Считает, что изменится у остальных операций с тем же названием, если поставить им выбранную категорию.
internal static class SameTitleSummary
{
    // Операции, у которых эта категория уже стоит, не меняются.
    public static int CountChanged(IEnumerable<SameTitleCount> counts, string? category)
    {
        return string.IsNullOrWhiteSpace(category)
            ? 0
            : counts.Where(count => !IsSameCategory(count.Category, category)).Sum(count => count.Count);
    }

    // Из них те, у которых другая категория будет заменена.
    public static int CountReplaced(IEnumerable<SameTitleCount> counts, string? category)
    {
        return CountChanged(counts.Where(count => count.Category is not null), category);
    }

    private static bool IsSameCategory(string? name, string other)
    {
        return string.Equals(name, other.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
