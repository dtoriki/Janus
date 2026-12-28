namespace Janus.Budget.Contracts;

/// <summary>
/// Итог загрузки выписки.
/// </summary>
/// <param name="AddedCount">Число добавленных операций.</param>
/// <param name="KnownCount">Число операций, загруженных раньше.</param>
/// <param name="RemovedCount">Число удалённых операций, которые банк отменил до проведения.</param>
/// <param name="TransferCount">Число доходов и расходов, которые стали переводами между счетами пользователя. Пара из дохода и расхода — один перевод.</param>
public sealed record ImportResult(int AddedCount, int KnownCount, int RemovedCount, int TransferCount = 0);
