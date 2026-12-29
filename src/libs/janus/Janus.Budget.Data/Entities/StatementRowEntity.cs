using Janus.Budget.Contracts;

namespace Janus.Budget.Data.Entities;

/// <summary>
/// Строка банковской выписки в том виде, в каком её дал банк.
/// </summary>
/// <remarks>
/// Операцию строки определяет ключ: он записан в операции или в <see cref="RepaymentRecordEntity"/>. Правка операции строку не меняет.
/// </remarks>
public sealed class StatementRowEntity
{
    /// <summary>
    /// Возвращает или задаёт идентификатор владельца.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Возвращает или задаёт ключ строки в выписке.
    /// </summary>
    public string ImportKey { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт счёт, в выписке которого есть эта строка.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Возвращает или задаёт полный номер счёта в банке.
    /// </summary>
    public string AccountNumber { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт название счёта в банке.
    /// </summary>
    public string? AccountName { get; set; }

    /// <summary>
    /// Возвращает или задаёт вид строки: доход или расход.
    /// </summary>
    public OperationKind Kind { get; set; }

    /// <summary>
    /// Возвращает или задаёт день операции.
    /// </summary>
    public DateOnly Date { get; set; }

    /// <summary>
    /// Возвращает или задаёт день, когда банк провёл операцию.
    /// </summary>
    public DateOnly? PostedOn { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму. Она всегда больше нуля, направление определяет <see cref="Kind"/>.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Возвращает или задаёт обозначение валюты.
    /// </summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт полное описание операции.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Возвращает или задаёт название карты.
    /// </summary>
    public string? CardName { get; set; }

    /// <summary>
    /// Возвращает или задаёт номер карты, часть которого банк скрыл.
    /// </summary>
    public string? CardNumber { get; set; }

    /// <summary>
    /// Возвращает или задаёт статус операции.
    /// </summary>
    public string? Status { get; set; }

    /// <summary>
    /// Возвращает или задаёт категорию банка.
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// Возвращает или задаёт код вида торговой точки (MCC).
    /// </summary>
    public string? Mcc { get; set; }

    /// <summary>
    /// Возвращает или задаёт кэшбэк.
    /// </summary>
    public decimal? Cashback { get; set; }

    /// <summary>
    /// Возвращает или задаёт то, в чём начислен кэшбэк.
    /// </summary>
    public string? CashbackUnit { get; set; }

    /// <summary>
    /// Возвращает или задаёт комментарий.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Возвращает или задаёт номер договора, который назван в описании или комментарии.
    /// </summary>
    public string? ContractNumber { get; set; }

    /// <summary>
    /// Возвращает или задаёт день заключения договора.
    /// </summary>
    public DateOnly? ContractDate { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="StatementRowEntity"/>.
    /// </summary>
    public StatementRowEntity()
    {
    }
}
