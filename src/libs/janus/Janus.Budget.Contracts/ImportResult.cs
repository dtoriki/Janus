namespace Janus.Budget.Contracts;

/// <summary>
/// Итог загрузки выписки.
/// </summary>
/// <param name="AddedCount">Число добавленных операций.</param>
/// <param name="KnownCount">Число операций, загруженных раньше.</param>
/// <param name="RemovedCount">Число удалённых операций, которые банк отменил до проведения.</param>
public sealed record ImportResult(int AddedCount, int KnownCount, int RemovedCount);
