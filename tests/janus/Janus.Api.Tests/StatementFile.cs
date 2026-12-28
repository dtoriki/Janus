using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Janus.Api.Tests;

// Строка вымышленной выписки. null оставляет ячейку пустой, как это делает банк.
internal sealed record StatementRow
{
    public string? Date { get; init; } = "20.12.2026";

    public string? Account { get; init; } = StatementFile.ACCOUNT;

    public string? AccountName { get; init; } = StatementFile.ACCOUNT_NAME;

    public string? CardName { get; init; } = "Карта";

    public string? Card { get; init; } = "220000******0000";

    public string? Description { get; init; } = @"GOROD\MAGAZIN";

    public string? Amount { get; init; } = "100.0";

    public string? Currency { get; init; } = "RUR";

    public string? Status { get; init; } = "Выполнен";

    public string? Category { get; init; } = "Продукты";

    public string? Mcc { get; init; } = "5411.0";

    public string? Kind { get; init; } = "Списание";

    // Пустой день проводки означает, что он совпадает с днём операции.
    public string? PostedDate { get; init; }

    public string? Comment { get; init; }

    public string? Cashback { get; init; }
}

/*
 * Собирает файл XLSX того же строения, что и выписка Альфа-Банка: тексты лежат в общей таблице, суммы и коды — числа,
 * последняя строка пустая. Все данные вымышлены.
 */
internal static class StatementFile
{
    public const string ACCOUNT = "40817810000000001234";
    public const string OTHER_ACCOUNT = "40817810000000005678";
    public const string ACCOUNT_NAME = "Текущий счёт";

    private static readonly string[] _header =
    [
        "Дата операции", "Дата проводки", "Название счета", "Номер счета", "Название карты", "Номер карты", "Описание операции",
        "Сумма", "Валюта", "Статус", "Категория", "MCC код", "Тип", "Комментарий", "Кэшбэк", "Тип кэшбэка",
    ];

    public static byte[] Create(params StatementRow[] rows)
    {
        return CreateSheet([_header, .. rows.Select(GetCells), [string.Empty]]);
    }

    public static byte[] CreateSheet(params string?[][] rows)
    {
        using MemoryStream stream = new();
        using (SpreadsheetDocument document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook))
        {
            WorkbookPart workbook = document.AddWorkbookPart();
            SharedStringTable texts = workbook.AddNewPart<SharedStringTablePart>().SharedStringTable = new SharedStringTable();
            WorksheetPart sheet = workbook.AddNewPart<WorksheetPart>();
            sheet.Worksheet = new Worksheet(new SheetData(rows.Select((cells, index) => CreateRow(cells, index + 1, texts))));
            workbook.Workbook = new Workbook(
                new Sheets(new Sheet() { Name = "Sheet1", SheetId = 1, Id = workbook.GetIdOfPart(sheet) }));
        }

        return stream.ToArray();
    }

    private static string?[] GetCells(StatementRow row)
    {
        return
        [
            row.Date, row.PostedDate ?? row.Date, row.AccountName, row.Account, row.Card is null ? null : row.CardName, row.Card, row.Description,
            row.Amount, row.Currency, row.Status, row.Category, row.Mcc, row.Kind, row.Comment,
            row.Cashback, row.Cashback is null ? null : "Рубли",
        ];
    }

    private static Row CreateRow(string?[] values, int number, SharedStringTable texts)
    {
        Row row = new() { RowIndex = (uint)number };
        for (int column = 0; column < values.Length; column++)
        {
            Cell cell = new() { CellReference = $"{(char)('A' + column)}{number}" };
            if (values[column] is { } value)
            {
                bool isNumber = number > 1 && (_header[column] is "Сумма" or "MCC код" or "Кэшбэк");
                if (!isNumber)
                {
                    texts.AppendChild(new SharedStringItem(new Text(value)));
                    cell.DataType = CellValues.SharedString;
                }

                cell.CellValue = new CellValue(isNumber ? value : (texts.ChildElements.Count - 1).ToString());
            }

            row.AppendChild(cell);
        }

        return row;
    }
}
