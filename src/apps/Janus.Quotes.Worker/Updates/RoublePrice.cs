using Janus.Budget.Contracts;

namespace Janus.Quotes.Worker.Updates;

// Переводит цену биржи в рубли за одну бумагу.
internal static class RoublePrice
{
    private const decimal PERCENT = 100m;

    // «SUR» — рубль в текущих данных биржи, «RUB» — в истории.
    public static bool IsRouble(string currency)
    {
        return currency is "SUR" or "RUB";
    }

    // Акции и фонды торгуются в рублях, даже если номинал у них в другой валюте. Цена облигации — процент от номинала.
    public static bool NeedsRate(SecurityKind kind, string faceCurrency)
    {
        return kind == SecurityKind.Bond && !IsRouble(faceCurrency);
    }

    public static decimal Convert(SecurityKind kind, decimal price, decimal faceValue, decimal rate)
    {
        return kind == SecurityKind.Bond ? price / PERCENT * faceValue * rate : price;
    }
}
