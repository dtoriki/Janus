namespace Janus.Budget.Contracts;

/// <summary>
/// Остаток счёта до и после операции. Операции одного дня идут в том же порядке, что и в списке.
/// </summary>
/// <param name="Before">Остаток до операции.</param>
/// <param name="After">Остаток после операции.</param>
public sealed record BalanceStep(decimal Before, decimal After);
