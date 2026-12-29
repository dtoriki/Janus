namespace Janus.Budget.Contracts;

/// <summary>
/// Кредитный счёт, на который в день расхода пришла такая же сумма.
/// </summary>
/// <param name="AccountId">Кредитный счёт.</param>
/// <param name="ContractNumber">Номер договора из описания поступления либо <see langword="null"/>, если банк его не назвал.</param>
public sealed record RepaymentCandidate(Guid AccountId, [property: Sensitive] string? ContractNumber);
