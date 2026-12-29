using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Janus.Budget.Contracts;

namespace Janus.Quotes.Worker.Sources;

/*
 * Читает информационный сервер Московской биржи. Он открыт без ключа и отдаёт весь режим торгов одним ответом,
 * цены в нём отстают на 15 минут.
 */
internal sealed class ExchangeClient
{
    private const string BONDS_MARKET = "bonds";
    private const string SECURITIES = "securities";
    private const string MARKET_DATA = "marketdata";
    private const string HISTORY = "history";
    private const string ROUBLE = "RUB";

    // Паи биржевых, открытых, интервальных и закрытых фондов. Остальные бумаги рынка акций — акции и расписки.
    private static readonly string[] _fundTypes = ["J", "9", "A", "B"];

    private readonly HttpClient _httpClient;

    public ExchangeClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        _httpClient = httpClient;
    }

    public async IAsyncEnumerable<ExchangeSecurity> GetSecuritiesAsync(
        ExchangeBoard board,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using JsonDocument document = await GetAsync(
            $"engines/stock/markets/{board.Market}/boards/{board.Code}/securities.json?iss.meta=off&iss.only=securities"
                + "&securities.columns=SECID,SHORTNAME,SECNAME,ISIN,SECTYPE",
            cancellationToken).ConfigureAwait(false);
        ExchangeTable table = new(document.RootElement.GetProperty(SECURITIES));
        for (int row = 0; row < table.Count; row++)
        {
            yield return new ExchangeSecurity(
                table.GetText(row, "SECID")!,
                GetKind(board, table.GetText(row, "SECTYPE")),
                table.GetText(row, "SHORTNAME") ?? table.GetText(row, "SECID")!,
                table.GetText(row, "SECNAME") ?? table.GetText(row, "SHORTNAME") ?? table.GetText(row, "SECID")!,
                table.GetText(row, "ISIN"));
        }
    }

    // Бумаг, по которым не было ни одной сделки, в ответе нет.
    public async IAsyncEnumerable<ExchangePrice> GetPricesAsync(
        ExchangeBoard board,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using JsonDocument document = await GetAsync(
            $"engines/stock/markets/{board.Market}/boards/{board.Code}/securities.json?iss.meta=off&iss.only=securities,marketdata"
                + "&securities.columns=SECID,SECTYPE,PREVPRICE,PREVDATE,ACCRUEDINT,FACEVALUE,FACEUNIT"
                + "&marketdata.columns=SECID,OPEN,HIGH,LOW,LAST,TIME,SYSTIME",
            cancellationToken).ConfigureAwait(false);
        ExchangeTable securities = new(document.RootElement.GetProperty(SECURITIES));
        ExchangeTable market = new(document.RootElement.GetProperty(MARKET_DATA));
        Dictionary<string, int> marketRows = Enumerable.Range(0, market.Count).ToDictionary(row => market.GetText(row, "SECID")!);
        for (int row = 0; row < securities.Count; row++)
        {
            string code = securities.GetText(row, "SECID")!;
            decimal? previous = securities.GetNumber(row, "PREVPRICE");
            decimal? last = marketRows.TryGetValue(code, out int marketRow) ? market.GetNumber(marketRow, "LAST") : null;
            DateTimeOffset? pricedAt = last is null
                ? GetPreviousTime(securities.GetDate(row, "PREVDATE"))
                : GetTradeTime(market.GetText(marketRow, "SYSTIME"), market.GetText(marketRow, "TIME"));

            if ((last ?? previous) is { } price && price > 0 && pricedAt is not null)
            {
                yield return new ExchangePrice(
                    code,
                    GetKind(board, securities.GetText(row, "SECTYPE")),
                    price,
                    previous,
                    securities.GetNumber(row, "ACCRUEDINT") ?? 0,
                    securities.GetNumber(row, "FACEVALUE") ?? 0,
                    securities.GetText(row, "FACEUNIT") ?? ROUBLE,
                    pricedAt.Value,
                    last is null ? null : market.GetNumber(marketRow, "OPEN"),
                    last is null ? null : market.GetNumber(marketRow, "HIGH"),
                    last is null ? null : market.GetNumber(marketRow, "LOW"));
            }
        }
    }

    // Биржа отдаёт историю всех режимов торгов страницами и сообщает, сколько строк всего.
    public async IAsyncEnumerable<ClosePrice> GetHistoryAsync(
        SecurityKind kind,
        string code,
        DateOnly from,
        DateOnly till,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string market = kind == SecurityKind.Bond ? BONDS_MARKET : "shares";
        string address = $"history/engines/stock/markets/{market}/securities/{Uri.EscapeDataString(code)}.json?iss.meta=off"
            + $"&from={from:yyyy-MM-dd}&till={till:yyyy-MM-dd}"
            + "&history.columns=BOARDID,TRADEDATE,OPEN,HIGH,LOW,CLOSE,LEGALCLOSEPRICE,ACCINT,FACEVALUE,FACEUNIT";

        int start = 0;
        int count;
        do
        {
            using JsonDocument document = await GetAsync($"{address}&start={start.ToString(CultureInfo.InvariantCulture)}", cancellationToken).ConfigureAwait(false);
            ExchangeTable page = new(document.RootElement.GetProperty(HISTORY));
            count = page.Count;
            start += count;

            for (int row = 0; row < count; row++)
            {
                decimal price = page.GetNumber(row, "CLOSE") ?? page.GetNumber(row, "LEGALCLOSEPRICE") ?? 0;
                if (price > 0 && page.GetDate(row, "TRADEDATE") is { } date)
                {
                    // Без сделок цен дня нет, а расчётная цена закрытия бывает и за их пределами.
                    decimal open = page.GetNumber(row, "OPEN") ?? price;

                    yield return new ClosePrice(
                        date,
                        page.GetText(row, "BOARDID") ?? string.Empty,
                        price,
                        open,
                        Math.Max(page.GetNumber(row, "HIGH") ?? price, Math.Max(open, price)),
                        Math.Min(page.GetNumber(row, "LOW") ?? price, Math.Min(open, price)),
                        page.GetNumber(row, "ACCINT") ?? 0,
                        page.GetNumber(row, "FACEVALUE") ?? 0,
                        page.GetText(row, "FACEUNIT") ?? ROUBLE);
                }
            }
        }
        while (count > 0);
    }

    private async Task<JsonDocument> GetAsync(string address, CancellationToken cancellationToken)
    {
        await using Stream stream = await _httpClient.GetStreamAsync(address, cancellationToken).ConfigureAwait(false);

        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static SecurityKind GetKind(ExchangeBoard board, string? type)
    {
        if (board.Market == BONDS_MARKET)
        {
            return SecurityKind.Bond;
        }

        return _fundTypes.Contains(type) ? SecurityKind.Fund : SecurityKind.Share;
    }

    private static DateTimeOffset? GetPreviousTime(DateOnly? date)
    {
        return date is null ? null : MoscowTime.GetNoon(date.Value);
    }

    // Ночью в ответе ещё вчерашние сделки. Тогда их время больше времени самого ответа.
    private static DateTimeOffset? GetTradeTime(string? answeredAt, string? time)
    {
        if (!DateTime.TryParseExact(answeredAt, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime answered)
            || !TimeOnly.TryParseExact(time, "HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly traded))
        {
            return null;
        }

        DateTime tradedAt = answered.Date + traded.ToTimeSpan();

        return new DateTimeOffset(tradedAt > answered ? tradedAt.AddDays(-1) : tradedAt, MoscowTime.OFFSET);
    }
}
