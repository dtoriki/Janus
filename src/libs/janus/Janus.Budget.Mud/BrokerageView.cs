namespace Janus.Budget.Mud;

/// <summary>
/// Что показывает график брокерского счёта.
/// </summary>
public enum BrokerageView
{
    /// <summary>
    /// Стоимость счёта по дням.
    /// </summary>
    Value,

    /// <summary>
    /// Цены одной бумаги в виде свечей.
    /// </summary>
    Candles,
}
