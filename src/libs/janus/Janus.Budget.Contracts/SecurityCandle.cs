namespace Janus.Budget.Contracts;

/// <summary>
/// Цены одной бумаги за торговый день в рублях, без накопленного купонного дохода.
/// </summary>
/// <param name="Date">Торговый день.</param>
/// <param name="Open">Цена первой сделки.</param>
/// <param name="High">Наибольшая цена.</param>
/// <param name="Low">Наименьшая цена.</param>
/// <param name="Close">Цена закрытия. За текущий день это последняя известная цена.</param>
public sealed record SecurityCandle(DateOnly Date, decimal Open, decimal High, decimal Low, decimal Close);
