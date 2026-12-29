namespace Janus.Budget.Contracts;

/// <summary>
/// Строка банковской выписки, из которой загружена операция.
/// </summary>
/// <param name="AccountId">Счёт, в выписке которого есть строка.</param>
/// <param name="Kind">Вид строки: доход или расход.</param>
/// <param name="Date">День операции.</param>
/// <param name="Amount">Сумма, всегда больше нуля.</param>
public sealed record StatementRecord(Guid AccountId, OperationKind Kind, DateOnly Date, decimal Amount)
{
    /// <summary>
    /// Возвращает или инициализирует признак того, что данные банка сохранены. Без них известны только параметры строки.
    /// </summary>
    public bool IsComplete { get; init; }

    /// <summary>
    /// Возвращает или инициализирует день, когда банк провёл операцию.
    /// </summary>
    public DateOnly? PostedOn { get; init; }

    /// <summary>
    /// Возвращает или инициализирует название счёта в банке.
    /// </summary>
    [NotSensitive]
    public string? AccountName { get; init; }

    /// <summary>
    /// Возвращает или инициализирует полный номер счёта в банке.
    /// </summary>
    [Sensitive]
    public string? AccountNumber { get; init; }

    /// <summary>
    /// Возвращает или инициализирует обозначение валюты, как его пишет банк.
    /// </summary>
    [NotSensitive]
    public string? Currency { get; init; }

    /// <summary>
    /// Возвращает или инициализирует название карты.
    /// </summary>
    [NotSensitive]
    public string? CardName { get; init; }

    /// <summary>
    /// Возвращает или инициализирует номер карты, часть которого банк скрыл.
    /// </summary>
    [Sensitive]
    public string? CardNumber { get; init; }

    /// <summary>
    /// Возвращает или инициализирует статус операции.
    /// </summary>
    [NotSensitive]
    public string? Status { get; init; }

    /// <summary>
    /// Возвращает или инициализирует категорию банка.
    /// </summary>
    [NotSensitive]
    public string? Category { get; init; }

    /// <summary>
    /// Возвращает или инициализирует код вида торговой точки (MCC).
    /// </summary>
    [NotSensitive]
    public string? Mcc { get; init; }

    /// <summary>
    /// Возвращает или инициализирует кэшбэк.
    /// </summary>
    public decimal? Cashback { get; init; }

    /// <summary>
    /// Возвращает или инициализирует то, в чём начислен кэшбэк.
    /// </summary>
    [NotSensitive]
    public string? CashbackUnit { get; init; }

    /// <summary>
    /// Возвращает или инициализирует комментарий.
    /// </summary>
    [Sensitive]
    public string? Comment { get; init; }

    /// <summary>
    /// Возвращает или инициализирует полное описание операции.
    /// </summary>
    [Sensitive]
    public string? Description { get; init; }

    /// <summary>
    /// Возвращает или инициализирует номер договора из описания.
    /// </summary>
    [Sensitive]
    public string? ContractNumber { get; init; }

    /// <summary>
    /// Возвращает или инициализирует день заключения договора.
    /// </summary>
    public DateOnly? ContractDate { get; init; }
}
