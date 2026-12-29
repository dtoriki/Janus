namespace Janus.Budget.Contracts;

/// <summary>
/// Данные нового или изменяемого накопительного счёта.
/// </summary>
public sealed record SaveSavingsAccountRequest : SaveAccountRequest
{
    /// <summary>
    /// Возвращает или инициализирует остаток, на который начисляются проценты.
    /// </summary>
    public InterestBasis Basis { get; init; }

    /// <summary>
    /// Возвращает или инициализирует ставку в процентах годовых либо <see langword="null"/>, если нужна итоговая ставка последней выплаты.
    /// </summary>
    public decimal? Rate { get; init; }

    /// <summary>
    /// Возвращает или инициализирует сумму в рублях, до которой действует <see cref="Rate"/>, либо <see langword="null"/>, если предела нет.
    /// Указывается только вместе с <see cref="Rate"/> и <see cref="BaseRate"/>.
    /// </summary>
    public decimal? RateLimit { get; init; }

    /// <summary>
    /// Возвращает или инициализирует ставку в процентах годовых для денег сверх <see cref="RateLimit"/> либо <see langword="null"/>, если предела нет.
    /// </summary>
    public decimal? BaseRate { get; init; }
}
