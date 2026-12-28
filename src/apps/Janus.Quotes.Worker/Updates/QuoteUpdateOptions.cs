using Janus.Quotes.Worker.Sources;

namespace Janus.Quotes.Worker.Updates;

/// <summary>
/// Параметры обновления цен.
/// </summary>
public sealed class QuoteUpdateOptions
{
    /// <summary>
    /// Имя секции конфигурации, из которой загружаются параметры.
    /// </summary>
    public const string SECTION_NAME = "QuoteUpdates";

    /// <summary>
    /// Возвращает или задаёт время между запросами цен. Значение по умолчанию — 1 минута.
    /// </summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Возвращает или задаёт время между обновлениями справочника бумаг и курсов валют. Значение по умолчанию — 1 час.
    /// </summary>
    public TimeSpan DirectoryInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Возвращает или задаёт время между проверками новых цен закрытия одной бумаги. Значение по умолчанию — 1 час.
    /// </summary>
    public TimeSpan HistoryInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>
    /// Возвращает или задаёт предельное время одного запроса. Значение по умолчанию — 30 секунд.
    /// </summary>
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Возвращает или задаёт адрес информационного сервера Московской биржи. Он заканчивается косой чертой.
    /// </summary>
    public Uri? ExchangeAddress { get; set; }

    /// <summary>
    /// Возвращает или задаёт адрес курсов Банка России. Он заканчивается косой чертой.
    /// </summary>
    public Uri? RatesAddress { get; set; }

    /// <summary>
    /// Возвращает или задаёт режимы торгов, цены которых запрашиваются. Если бумага есть в нескольких, важен первый.
    /// </summary>
    public ExchangeBoard[] Boards { get; set; } = [];

    /// <summary>
    /// Возвращает или задаёт коды режимов торгов, из истории которых берутся цены закрытия. Если за день цена есть в нескольких, важен первый.
    /// </summary>
    public string[] HistoryBoards { get; set; } = [];
}
