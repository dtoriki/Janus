using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Счета погашения: с какого счёта ушли деньги и какой кредитный счёт погашен. Погашение — это перевод на кредитный счёт, который уменьшил долг.
 */
internal static class RepaymentAccounts
{
    public static IEnumerable<AccountDetails> SelectCards(IEnumerable<AccountDetails> accounts)
    {
        return accounts.OfType<CreditAccountDetails>();
    }

    public static bool IsRepayment(OperationDetails operation, IEnumerable<AccountDetails> accounts)
    {
        return operation is { Kind: OperationKind.Transfer, Repaid: > 0 } && IsCard(accounts, operation.TargetAccountId);
    }

    /*
     * Предлагает счета по тем, что уже выбраны. Счёт, который пользователь раньше указал для договора этой операции, важнее остальных.
     * Кредитный счёт среди них — тот, который погашен, даже если деньги записаны как расход с него.
     * Если кредитных счетов несколько и ни один не выбран, какой из них погашен, решает пользователь.
     */
    public static (Guid SourceId, Guid? CardId) Suggest(IReadOnlyList<AccountDetails> accounts, Guid accountId, Guid? targetId, Guid? contractAccountId = null)
    {
        AccountDetails[] cards = SelectCards(accounts).ToArray();
        Guid? cardId = IsCard(accounts, contractAccountId) ? contractAccountId
            : IsCard(accounts, targetId) ? targetId
            : IsCard(accounts, accountId) ? accountId
            : cards.Length == 1 ? cards[0].Id : null;

        if (accountId != cardId && accounts.Any(account => account.Id == accountId))
        {
            return (accountId, cardId);
        }

        // Обычно кредитку гасят со своего счёта, а не с другой кредитки и не с брокерского счёта.
        AccountDetails? source = accounts
            .Where(account => account.Id != cardId)
            .OrderBy(account => account is CreditAccountDetails or BrokerageAccountDetails)
            .FirstOrDefault();

        return (source?.Id ?? accountId, cardId);
    }

    private static bool IsCard(IEnumerable<AccountDetails> accounts, Guid? id)
    {
        return SelectCards(accounts).Any(card => card.Id == id);
    }
}
