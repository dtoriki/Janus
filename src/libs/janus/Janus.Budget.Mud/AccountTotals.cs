using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/// <summary>
/// Складывает остатки счетов. Свои деньги и долг по кредитным счетам считаются отдельно, лимит в суммы не входит.
/// </summary>
public static class AccountTotals
{
    /// <summary>
    /// Возвращает остаток на счетах, где лежат свои деньги.
    /// </summary>
    /// <param name="accounts">Счета.</param>
    /// <returns>Сумма остатков в рублях.</returns>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="accounts"/> равен <see langword="null"/>.</exception>
    public static decimal GetOwn(IReadOnlyList<AccountDetails> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        return accounts.Where(account => account.IsOwnMoney).Sum(account => account.Balance);
    }

    /// <summary>
    /// Возвращает долг по кредитным счетам. Свои деньги на одном из них долг на другом не уменьшают.
    /// </summary>
    /// <param name="accounts">Счета.</param>
    /// <returns>Сумма долгов в рублях, без знака минус.</returns>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="accounts"/> равен <see langword="null"/>.</exception>
    public static decimal GetCreditDebt(IReadOnlyList<AccountDetails> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        return accounts.OfType<CreditAccountDetails>().Sum(account => Math.Max(0, -account.Balance));
    }
}
