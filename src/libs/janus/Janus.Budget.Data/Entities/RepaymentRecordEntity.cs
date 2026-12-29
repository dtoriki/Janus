namespace Janus.Budget.Data.Entities;

/// <summary>
/// Запись выписки кредитного счёта о погашении, которое уже есть среди операций.
/// </summary>
/// <remarks>
/// Банк показывает погашение и поступлением на кредитный счёт, и списанием в счёт долга. Денег второе не меняет.
/// </remarks>
public sealed class RepaymentRecordEntity
{
    /// <summary>
    /// Возвращает или задаёт идентификатор владельца.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// Возвращает или задаёт ключ этой записи в выписке.
    /// </summary>
    public string ImportKey { get; set; } = string.Empty;

    /// <summary>
    /// Возвращает или задаёт идентификатор погашения, к которому относится запись.
    /// </summary>
    public Guid OperationId { get; set; }

    /// <summary>
    /// Возвращает или задаёт сумму записи. Одно погашение банк может разделить на несколько записей.
    /// </summary>
    public decimal Amount { get; set; }

    /// <summary>
    /// Возвращает или задаёт кредитный счёт, в выписке которого есть эта запись.
    /// </summary>
    public Guid AccountId { get; set; }

    /// <summary>
    /// Возвращает или задаёт поправку начального остатка этого счёта: она заменяет списание, которого среди операций нет.
    /// </summary>
    public decimal OpeningChange { get; set; }

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="RepaymentRecordEntity"/>.
    /// </summary>
    public RepaymentRecordEntity()
    {
    }
}
