namespace Janus.Budget.Contracts;

/// <summary>
/// Данные нового или изменяемого брокерского счёта. Начальный остаток — свободные деньги до первой операции и сделки.
/// </summary>
public sealed record SaveBrokerageAccountRequest : SaveAccountRequest;
