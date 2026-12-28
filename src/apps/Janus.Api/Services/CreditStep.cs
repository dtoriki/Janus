namespace Janus.Api.Services;

// Сколько операция добавила к долгу кредитных счетов и сколько погасила.
internal readonly record struct CreditStep(Guid OperationId, DateOnly Date, decimal Borrowed, decimal Repaid);
