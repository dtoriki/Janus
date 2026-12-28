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
}
