using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;

namespace Janus.Quotes.Worker.Sources;

// Читает официальные курсы Банка России.
internal sealed class RatesClient
{
    private static readonly CultureInfo _culture = CultureInfo.GetCultureInfo("ru-RU");

    private readonly HttpClient _httpClient;

    public RatesClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        _httpClient = httpClient;
    }

    // Возвращает последние установленные курсы.
    public async IAsyncEnumerable<CurrencyRate> GetLatestAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        XDocument document = await GetAsync("XML_daily.asp", cancellationToken).ConfigureAwait(false);
        foreach (XElement rate in document.Descendants("Valute"))
        {
            yield return new CurrencyRate(rate.Attribute("ID")!.Value, rate.Element("CharCode")!.Value, GetUnitRate(rate));
        }
    }

    // Возвращает курсы одной валюты по дням. На выходные и праздники курсы не устанавливаются, и таких дней в ответе нет.
    public async Task<SortedList<DateOnly, decimal>> GetHistoryAsync(string id, DateOnly from, DateOnly till, CancellationToken cancellationToken)
    {
        string address = string.Create(
            CultureInfo.InvariantCulture,
            $"XML_dynamic.asp?date_req1={from:dd'/'MM'/'yyyy}&date_req2={till:dd'/'MM'/'yyyy}&VAL_NM_RQ={Uri.EscapeDataString(id)}");
        XDocument document = await GetAsync(address, cancellationToken).ConfigureAwait(false);

        SortedList<DateOnly, decimal> rates = [];
        foreach (XElement record in document.Descendants("Record"))
        {
            rates[DateOnly.ParseExact(record.Attribute("Date")!.Value, "dd.MM.yyyy", CultureInfo.InvariantCulture)] = GetUnitRate(record);
        }

        return rates;
    }

    private async Task<XDocument> GetAsync(string address, CancellationToken cancellationToken)
    {
        await using Stream stream = await _httpClient.GetStreamAsync(address, cancellationToken).ConfigureAwait(false);
        using XmlReader reader = XmlReader.Create(stream, new XmlReaderSettings() { Async = true });

        return await XDocument.LoadAsync(reader, LoadOptions.None, cancellationToken).ConfigureAwait(false);
    }

    private static decimal GetUnitRate(XElement rate)
    {
        return decimal.Parse(rate.Element("Value")!.Value, NumberStyles.Number, _culture)
            / decimal.Parse(rate.Element("Nominal")!.Value, NumberStyles.Number, _culture);
    }
}
