namespace Janus.Budget.Contracts;

/// <summary>
/// Движение денег за период. Переводы между обычными счетами в него не входят.
/// </summary>
/// <param name="Income">Доходы по категориям, от большей суммы к меньшей.</param>
/// <param name="Expenses">Расходы по категориям, от большей суммы к меньшей.</param>
/// <param name="IncomeByMcc">Те же доходы по MCC, от большей суммы к меньшей.</param>
/// <param name="ExpensesByMcc">Те же расходы по MCC, от большей суммы к меньшей.</param>
/// <param name="IncomeByTitle">Те же доходы по названиям операций, от большей суммы к меньшей.</param>
/// <param name="ExpensesByTitle">Те же расходы по названиям операций, от большей суммы к меньшей.</param>
/// <param name="AccountKinds">Движение денег по счетам, где деньги не свои, по видам счетов. В доходы и расходы оно не входит.</param>
/// <param name="ClosingBalance">Остаток на обычных счетах, без кредитных, в конце последнего дня периода.</param>
/// <param name="FirstOperationOn">День самой ранней операции пользователя либо <see langword="null"/>, если операций нет.</param>
public sealed record FlowReport(
    IReadOnlyList<CategoryTotal> Income,
    IReadOnlyList<CategoryTotal> Expenses,
    IReadOnlyList<MccTotal> IncomeByMcc,
    IReadOnlyList<MccTotal> ExpensesByMcc,
    IReadOnlyList<TitleTotal> IncomeByTitle,
    IReadOnlyList<TitleTotal> ExpensesByTitle,
    IReadOnlyList<AccountKindFlow> AccountKinds,
    decimal ClosingBalance,
    DateOnly? FirstOperationOn);
