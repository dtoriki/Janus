namespace Janus.Budget.Contracts;

/// <summary>
/// Движение денег по одному счёту за период.
/// </summary>
/// <param name="OpeningBalance">Остаток на начало первого дня периода, в рублях.</param>
/// <param name="ClosingBalance">Остаток в конце последнего дня периода, в рублях.</param>
/// <param name="Income">Доходы по категориям, от большей суммы к меньшей.</param>
/// <param name="Expenses">Расходы по категориям, от большей суммы к меньшей.</param>
/// <param name="IncomeByMcc">Те же доходы по MCC, от большей суммы к меньшей.</param>
/// <param name="ExpensesByMcc">Те же расходы по MCC, от большей суммы к меньшей.</param>
/// <param name="IncomeByTitle">Те же доходы по названиям операций, от большей суммы к меньшей.</param>
/// <param name="ExpensesByTitle">Те же расходы по названиям операций, от большей суммы к меньшей.</param>
/// <param name="TransfersIn">Сумма переводов с других счетов пользователя.</param>
/// <param name="TransfersOut">Сумма переводов на другие счета пользователя.</param>
/// <param name="FirstOperationOn">День самой ранней операции по счёту либо <see langword="null"/>, если операций нет.</param>
public sealed record AccountReport(
    decimal OpeningBalance,
    decimal ClosingBalance,
    IReadOnlyList<CategoryTotal> Income,
    IReadOnlyList<CategoryTotal> Expenses,
    IReadOnlyList<MccTotal> IncomeByMcc,
    IReadOnlyList<MccTotal> ExpensesByMcc,
    IReadOnlyList<TitleTotal> IncomeByTitle,
    IReadOnlyList<TitleTotal> ExpensesByTitle,
    decimal TransfersIn,
    decimal TransfersOut,
    DateOnly? FirstOperationOn);
