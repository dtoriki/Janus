namespace Janus.Budget.Contracts;

/// <summary>
/// Число операций с одним названием, у которых одна и та же категория.
/// </summary>
/// <param name="Category">Название категории либо <see langword="null"/> для операций без категории.</param>
/// <param name="Count">Число операций, всегда больше нуля.</param>
public sealed record SameTitleCount([property: NotSensitive] string? Category, [property: NotSensitive] int Count);
