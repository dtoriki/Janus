namespace Janus.Budget.Contracts;

/// <summary>
/// Вид ценной бумаги.
/// </summary>
public enum SecurityKind
{
    /// <summary>
    /// Акция или депозитарная расписка.
    /// </summary>
    Share,

    /// <summary>
    /// Пай фонда.
    /// </summary>
    Fund,

    /// <summary>
    /// Облигация.
    /// </summary>
    Bond,
}
