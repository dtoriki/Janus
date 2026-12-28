namespace Janus.Api.Statements;

// Счёт выписки: название в банке и вид из AccountKinds либо null, если счёт обычный.
internal sealed record BankAccount(string Name, string? Kind);

// Разобранная выписка: счета по их номерам, рублёвые операции и число операций в другой валюте.
internal sealed record BankStatement(
    IReadOnlyDictionary<string, BankAccount> Accounts,
    IReadOnlyList<StatementOperation> Operations,
    int ForeignCount);
