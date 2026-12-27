namespace Janus.Budget.Mud;

/// <summary>
/// Признак, по которому сложены доходы и расходы.
/// </summary>
public enum FlowGrouping
{
    /// <summary>
    /// Собственные категории пользователя.
    /// </summary>
    Category,

    /// <summary>
    /// Вид торговой точки (MCC).
    /// </summary>
    Mcc,

    /// <summary>
    /// Название операции.
    /// </summary>
    Title,
}
