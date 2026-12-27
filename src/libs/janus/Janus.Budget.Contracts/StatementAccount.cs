namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт в выписке и итоги его операций.
/// </summary>
/// <param name="Number">Номер счёта.</param>
/// <param name="Name">Название счёта в банке.</param>
/// <param name="Count">Число операций.</param>
/// <param name="Income">Сумма пополнений в рублях.</param>
/// <param name="Expenses">Сумма списаний в рублях.</param>
/// <param name="AccountId">Счёт пользователя, на который уже загружали операции этого счёта, либо <see langword="null"/>.</param>
public sealed record StatementAccount(
    string Number,
    string Name,
    int Count,
    decimal Income,
    decimal Expenses,
    Guid? AccountId);
