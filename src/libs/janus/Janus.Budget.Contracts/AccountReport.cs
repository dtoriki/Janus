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
/// <param name="TransfersIn">Сумма переводов с других счетов, включая те, от которых известен только номер.</param>
/// <param name="TransfersOut">Сумма переводов на другие счета, включая те, от которых известен только номер.</param>
/// <param name="FirstOperationOn">День самой ранней операции по счёту либо <see langword="null"/>, если операций нет.</param>
/// <param name="SaleProfit">Сумма прибыльных продаж бумаг, в рублях. Это доход, но в <paramref name="Income"/> его нет.</param>
/// <param name="SaleLoss">Сумма убыточных продаж бумаг без знака минус, в рублях. Это расход, но в <paramref name="Expenses"/> его нет.</param>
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
    DateOnly? FirstOperationOn,
    decimal SaleProfit = 0,
    decimal SaleLoss = 0);
