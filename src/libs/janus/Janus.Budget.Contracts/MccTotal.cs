namespace Janus.Budget.Contracts;

/// <summary>
/// Сумма операций с одним кодом вида торговой точки (MCC).
/// </summary>
/// <param name="Mcc">Код из четырёх цифр либо <see langword="null"/> для операций без кода.</param>
/// <param name="Amount">Сумма в рублях.</param>
public sealed record MccTotal([property: NotSensitive] string? Mcc, decimal Amount);
