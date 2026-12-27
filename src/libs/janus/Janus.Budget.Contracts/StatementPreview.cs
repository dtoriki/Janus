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
    int ForeignCount,
    IReadOnlyList<StatementAccount> Accounts);
