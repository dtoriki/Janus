namespace Janus.Budget.Contracts;

/// <summary>
/// Итог загрузки выписки.
/// </summary>
/// <param name="AddedCount">Число добавленных операций.</param>
/// <param name="KnownCount">Число операций, загруженных раньше.</param>
/// <param name="RemovedCount">Число удалённых операций, которые банк отменил до проведения.</param>
/// <param name="TransferCount">Число доходов и расходов, которые стали переводами между счетами пользователя. Пара из дохода и расхода — один перевод.</param>
public sealed record ImportResult(
    [property: NotSensitive] int AddedCount,
    [property: NotSensitive] int KnownCount,
    [property: NotSensitive] int RemovedCount,
    [property: NotSensitive] int TransferCount = 0);
