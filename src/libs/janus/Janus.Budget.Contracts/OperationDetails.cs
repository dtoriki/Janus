using System.Text.Json.Serialization;

namespace Janus.Budget.Contracts;

/// <summary>
/// Операция по счёту. Операция с будущей датой — плановый платёж: в остаток она входит с наступлением этой даты.
/// </summary>
/// <param name="Id">Идентификатор операции.</param>
/// <param name="Kind">Вид операции.</param>
/// <param name="Date">День операции.</param>
/// <param name="Amount">Сумма в рублях, всегда больше нуля.</param>
/// <param name="AccountId">Счёт расхода или дохода, а для перевода — счёт, с которого он сделан.</param>
/// <param name="TargetAccountId">Счёт, на который сделан перевод. У остальных операций — <see langword="null"/>.</param>
/// <param name="Category">Название категории либо <see langword="null"/>, если её нет. У перевода её нет никогда.</param>
/// <param name="Mcc">Код вида торговой точки либо <see langword="null"/>, если он не указан. У перевода его нет никогда.</param>
/// <param name="Title">Название либо <see langword="null"/>, если оно не задано. С MCC это название торговой точки, без него — чаще всего перевод, и в названии бывает имя человека.</param>
/// <param name="ExternalAccountNumber">
/// Номер счёта, с которого пришёл доход или на который ушёл расход, если такого счёта у пользователя нет. Такая операция — перевод,
/// в доходы и расходы она не входит. У остальных операций — <see langword="null"/>.
/// </param>
/// <param name="IsTrade">Признак денег за сделку с бумагами. В доходы и расходы они не входят, хотя вид операции — доход или расход.</param>
/// <param name="Borrowed">Сколько операция добавила к долгу по кредитным счетам, в рублях.</param>
/// <param name="Repaid">Сколько долга по кредитным счетам операция погасила, в рублях. Остальная сумма перевода на такой счёт — пополнение.</param>
public sealed record OperationDetails(
    Guid Id,
    OperationKind Kind,
    DateOnly Date,
    decimal Amount,
    Guid AccountId,
    Guid? TargetAccountId,
    [property: NotSensitive] string? Category,
    [property: NotSensitive] string? Mcc,
    [property: Sensitive(VisibleWith = nameof(OperationDetails.Mcc))] string? Title,
    [property: Sensitive] string? ExternalAccountNumber = null,
    bool IsTrade = false,
    decimal Borrowed = 0,
    decimal Repaid = 0)
{
    /// <summary>
    /// Возвращает признак перевода: между счетами пользователя либо на счёт, от которого известен только номер, или с него.
    /// </summary>
    [JsonIgnore]
    public bool IsTransfer => Kind == OperationKind.Transfer || ExternalAccountNumber is not null;
}
