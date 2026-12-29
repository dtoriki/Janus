using Janus.Budget.Contracts;

namespace Janus.Api.Statements;

// Что банк пишет о выплате процентов. Basis — остаток, на который они начислены, Month — первый день месяца, за который они начислены, Rate — итоговая ставка в процентах годовых.
internal readonly record struct BankInterest(InterestBasis? Basis, DateOnly? Month, decimal? Rate);
