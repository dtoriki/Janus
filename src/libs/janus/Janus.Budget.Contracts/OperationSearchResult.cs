namespace Janus.Budget.Contracts;

/// <summary>
/// Операции, найденные по тексту, и итоги по всем найденным, а не только по переданным.
/// </summary>
/// <param name="Count">Число найденных операций.</param>
/// <param name="Income">Сумма найденных доходов.</param>
/// <param name="Expenses">Сумма найденных расходов. Переводы не входят ни в доходы, ни в расходы.</param>
/// <param name="Operations">Запрошенная часть найденных операций, от поздних к ранним.</param>
public sealed record OperationSearchResult(
    [property: NotSensitive] int Count,
    decimal Income,
    decimal Expenses,
    IReadOnlyList<OperationDetails> Operations);
