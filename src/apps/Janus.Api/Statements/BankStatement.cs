namespace Janus.Api.Statements;

// Разобранная выписка: названия счетов по их номерам, рублёвые операции и число операций в другой валюте.
internal sealed record BankStatement(
    IReadOnlyDictionary<string, string> AccountNames,
    IReadOnlyList<StatementOperation> Operations,
    int ForeignCount);
