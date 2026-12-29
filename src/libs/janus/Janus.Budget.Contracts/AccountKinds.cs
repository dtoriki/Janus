namespace Janus.Budget.Contracts;

/// <summary>
/// Имена видов счетов в JSON. Счёт без вида — обычный.
/// </summary>
public static class AccountKinds
{
    /// <summary>
    /// Имя поля, в котором записан вид счёта.
    /// </summary>
    public const string DISCRIMINATOR = "kind";

    /// <summary>
    /// Кредитный счёт.
    /// </summary>
    public const string CREDIT = "credit";

    /// <summary>
    /// Брокерский счёт.
    /// </summary>
    public const string BROKERAGE = "brokerage";

    /// <summary>
    /// Накопительный счёт.
    /// </summary>
    public const string SAVINGS = "savings";

    /// <summary>
    /// Счёт, которого у пользователя в списке нет: от него известен только номер. Встречается только в <see cref="AccountKindFlow"/>.
    /// </summary>
    public const string EXTERNAL = "external";

    /// <summary>
    /// Бумаги, деньги за которые пришли на счёт или ушли с него. Встречается только в <see cref="AccountKindFlow"/>.
    /// </summary>
    public const string TRADES = "trades";
}
