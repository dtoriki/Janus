namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт из выписки и итоги его операций.
/// </summary>
/// <param name="Number">Номер счёта.</param>
/// <param name="Name">Название счёта в банке. Пустое, если в выписке есть только номер.</param>
/// <param name="Count">Число операций.</param>
/// <param name="Income">Сумма пополнений в рублях.</param>
/// <param name="Expenses">Сумма списаний в рублях.</param>
/// <param name="AccountId">Счёт пользователя, узнанный по банку и последним цифрам номера, либо <see langword="null"/>.</param>
/// <param name="Kind">Вид счёта из <see cref="AccountKinds"/>, узнанный по выписке, либо <see langword="null"/> для обычного.</param>
/// <param name="Settings">Данные этого вида, узнанные по выписке, либо <see langword="null"/>. Общие данные в них не заполнены.</param>
public sealed record StatementAccount(
    [property: Sensitive] string Number,
    [property: NotSensitive] string Name,
    [property: NotSensitive] int Count,
    decimal Income,
    decimal Expenses,
    Guid? AccountId,
    [property: NotSensitive] string? Kind = null,
    SaveAccountRequest? Settings = null);
