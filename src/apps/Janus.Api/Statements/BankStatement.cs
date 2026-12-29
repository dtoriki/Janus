using Janus.Budget.Contracts;

namespace Janus.Api.Statements;

// Счёт выписки: название в банке, вид из AccountKinds либо null, если счёт обычный, и данные этого вида, если они видны в выписке.
internal sealed record BankAccount(string Name, string? Kind, SaveAccountRequest? Settings = null);

// Разобранная выписка: счета по их номерам, рублёвые операции и число операций в другой валюте.
internal sealed record BankStatement(
    IReadOnlyDictionary<string, BankAccount> Accounts,
    IReadOnlyList<StatementOperation> Operations,
    int ForeignCount);
