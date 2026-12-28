namespace Janus.Budget.Contracts;

/// <summary>
/// Всё, что известно об операции.
/// </summary>
/// <param name="Operation">Операция.</param>
/// <param name="CreatedAt">Время, когда операция загружена или введена.</param>
/// <param name="Balance">Остаток счёта операции до и после неё, а для перевода — счёта, с которого он сделан.</param>
/// <param name="TargetBalance">Остаток счёта, на который сделан перевод. У остальных операций — <see langword="null"/>.</param>
/// <param name="Records">Строки выписки, из которых собрана операция. У операции, введённой вручную, их нет.</param>
/// <param name="Bank">Банк, из выписки которого загружена операция, либо <see langword="null"/>.</param>
/// <param name="IsPending">Признак того, что банк ещё не провёл операцию.</param>
/// <param name="ContractAccountId">Кредитный счёт, который пользователь раньше указал для договора этой операции, либо <see langword="null"/>.</param>
/// <param name="Candidates">Кредитные счета, на которые мог уйти этот расход. Если второй счёт известен или расход — покупка, их нет.</param>
public sealed record OperationCard(
    OperationDetails Operation,
    DateTimeOffset CreatedAt,
    BalanceStep Balance,
    BalanceStep? TargetBalance,
    IReadOnlyList<StatementRecord> Records,
    Bank? Bank,
    bool IsPending,
    Guid? ContractAccountId,
    IReadOnlyList<RepaymentCandidate> Candidates);
