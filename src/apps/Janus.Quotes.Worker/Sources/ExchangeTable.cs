using System.Globalization;
using System.Text.Json;

namespace Janus.Quotes.Worker.Sources;

// Таблица из ответа биржи: названия столбцов отдельно, строки — массивы значений. Столбца, которого у рынка нет, нет и в ответе.
internal sealed class ExchangeTable
{
    private readonly Dictionary<string, int> _columns;
    private readonly JsonElement[][] _rows;

    public int Count => _rows.Length;

    public ExchangeTable(JsonElement table)
    {
        _columns = table
            .GetProperty("columns")
            .EnumerateArray()
            .Select((column, index) => new { Name = column.GetString()!, Index = index })
            .ToDictionary(column => column.Name, column => column.Index);
        _rows = table
            .GetProperty("data")
            .EnumerateArray()
            .Select(row => row.EnumerateArray().ToArray())
            .ToArray();
    }

    public string? GetText(int row, string column)
    {
        JsonElement value = GetValue(row, column);

        return value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;
    }

    public decimal? GetNumber(int row, string column)
    {
        JsonElement value = GetValue(row, column);

        return value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : null;
    }

    public DateOnly? GetDate(int row, string column)
    {
        return DateOnly.TryParseExact(GetText(row, column), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date
            : null;
    }

    private JsonElement GetValue(int row, string column)
    {
        return _columns.TryGetValue(column, out int index) ? _rows[row][index] : default;
    }
}
