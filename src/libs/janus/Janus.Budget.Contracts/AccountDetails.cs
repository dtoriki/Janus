namespace Janus.Budget.Contracts;

/// <summary>
/// Счёт с остатком.
/// </summary>
/// <param name="Id">Идентификатор счёта.</param>
/// <param name="Name">Название.</param>
/// <param name="OpeningBalance">Остаток до первой операции, в рублях.</param>
/// <param name="Balance">Остаток на запрошенный день, в рублях.</param>
/// <param name="Bank">Банк, из выписки которого загружены операции, либо <see langword="null"/>.</param>
/// <param name="BankAccountDigits">Последние цифры номера счёта в банке либо <see langword="null"/>, если они не указаны.</param>
/// <param name="IsClosed">Признак закрытого счёта: пользователь им больше не пользуется, а операции по нему сохранены.</param>
public sealed record AccountDetails(
    Guid Id,
    string Name,
    decimal OpeningBalance,
    decimal Balance,
    Bank? Bank = null,
    string? BankAccountDigits = null,
    bool IsClosed = false);
