namespace Janus.Budget.Contracts;

/// <summary>
/// Содержание выписки до загрузки.
/// </summary>
/// <param name="Bank">Банк.</param>
/// <param name="From">День самой ранней операции.</param>
/// <param name="To">День самой поздней операции.</param>
/// <param name="ForeignCount">Число операций в другой валюте. Они не загружаются.</param>
/// <param name="Accounts">Счета выписки.</param>
public sealed record StatementPreview(
    Bank Bank,
    DateOnly From,
    DateOnly To,
    [property: NotSensitive] int ForeignCount,
    IReadOnlyList<StatementAccount> Accounts)
{
    /// <summary>
    /// Возвращает или инициализирует счета, на которые переводили деньги или с которых их получали. Их операций в выписке нет, известен только номер.
    /// Пополнения и списания посчитаны для них, а не для счетов выписки.
    /// </summary>
    public IReadOnlyList<StatementAccount> Counterparties { get; init; } = [];
}
