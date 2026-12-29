using Janus.Budget.Contracts;

namespace Janus.Api.Statements;

// Операция выписки. Key одинаков в любой выписке, где она есть. Category равна null, если банк не назвал ничего определённого.
// CounterpartyNumber — номер счёта, с которого пришли или на который ушли деньги, если банк его назвал.
internal sealed record StatementOperation(
    string Key,
    string AccountNumber,
    OperationKind Kind,
    DateOnly Date,
    decimal Amount,
    string? Mcc,
    string? Title,
    string? Category,
    bool IsPending,
    string? CounterpartyNumber = null)
{
    public required StatementRowText Row { get; init; }
}

// Остальные данные строки, какими их дал банк. Пустая ячейка — null. Договор банк называет в описании или в комментарии.
internal sealed record StatementRowText
{
    public string? AccountName { get; init; }

    public DateOnly? PostedOn { get; init; }

    public string Currency { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? CardName { get; init; }

    public string? CardNumber { get; init; }

    public string? Status { get; init; }

    public string? Category { get; init; }

    public decimal? Cashback { get; init; }

    public string? CashbackUnit { get; init; }

    public string? Comment { get; init; }

    public string? ContractNumber { get; init; }

    public DateOnly? ContractDate { get; init; }
}
