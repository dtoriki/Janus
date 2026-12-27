using Janus.Budget.Contracts;

namespace Janus.Api.Statements;

// Операция выписки. Key одинаков в любой выписке, где она есть. Category равна null, если банк не назвал ничего определённого.
internal sealed record StatementOperation(
    string Key,
    string AccountNumber,
    OperationKind Kind,
    DateOnly Date,
    decimal Amount,
    string? Mcc,
    string? Title,
    string? Category,
    bool IsPending);
