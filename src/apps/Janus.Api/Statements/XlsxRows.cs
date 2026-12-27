using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Janus.Api.Resources;

namespace Janus.Api.Statements;

/*
 * Читает первый лист файла XLSX: номер строки и тексты её ячеек по буквам столбцов. Пустых ячеек в наборе нет.
 * Размер распакованного листа ограничен: маленький архив может разворачиваться в гигабайты.
 */
internal static class XlsxRows
{
    private const int PART_MAX_CHARACTERS = 50_000_000;

    public static IEnumerable<(int Number, IReadOnlyDictionary<string, string> Cells)> Read(byte[] file)
    {
        using MemoryStream stream = new(file, writable: false);
        using SpreadsheetDocument document = Guard(() => SpreadsheetDocument.Open(
            stream,
            isEditable: false,
            new OpenSettings() { MaxCharactersInPart = PART_MAX_CHARACTERS }));
        (WorksheetPart sheet, string[] texts) = Guard(() => (GetFirstSheet(document), ReadTexts(document)));

        using OpenXmlReader reader = Guard(() => OpenXmlReader.Create(sheet));
        int number = 0;

        while (Guard(() => ReadRow(reader)) is { } row)
        {
            number = (int?)row.RowIndex?.Value ?? number + 1;

            yield return (number, Guard(() => GetCells(row, texts)));
        }
    }

    private static WorksheetPart GetFirstSheet(SpreadsheetDocument document)
    {
        string? id = document.WorkbookPart?.Workbook?.Descendants<Sheet>().FirstOrDefault()?.Id?.Value;

        return id is not null && document.WorkbookPart!.TryGetPartById(id, out OpenXmlPart? part) && part is WorksheetPart sheet
            ? sheet
            : throw new InvalidDataException("В книге нет листа.");
    }

    // Excel хранит повторяющиеся тексты отдельно, а в ячейке пишет номер текста.
    private static string[] ReadTexts(SpreadsheetDocument document)
    {
        return document.WorkbookPart?.SharedStringTablePart?.SharedStringTable?
            .Elements<SharedStringItem>()
            .Select(item => item.InnerText)
            .ToArray()
            ?? [];
    }

    private static Row? ReadRow(OpenXmlReader reader)
    {
        while (reader.Read())
        {
            if (reader.IsStartElement && reader.ElementType == typeof(Row))
            {
                return (Row?)reader.LoadCurrentElement();
            }
        }

        return null;
    }

    private static Dictionary<string, string> GetCells(Row row, string[] texts)
    {
        Dictionary<string, string> cells = [];
        foreach (Cell cell in row.Elements<Cell>())
        {
            string column = (cell.CellReference?.Value ?? string.Empty).TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            string text = GetText(cell, texts).Trim();

            if (text.Length > 0)
            {
                cells[column] = text;
            }
        }

        return cells;
    }

    private static string GetText(Cell cell, string[] texts)
    {
        string value = cell.CellValue?.Text ?? cell.InlineString?.InnerText ?? string.Empty;

        return cell.DataType?.Value == CellValues.SharedString && value.Length > 0
            ? texts[int.Parse(value, System.Globalization.CultureInfo.InvariantCulture)]
            : value;
    }

    // Повреждённый файл — ошибка пользователя, а не сервера.
    private static TResult Guard<TResult>(Func<TResult> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception
            is OpenXmlPackageException
            or InvalidDataException
            or FormatException
            or XmlException
            or IOException
            or ArgumentException
            or InvalidOperationException
            or OverflowException
            or IndexOutOfRangeException)
        {
            throw new StatementFormatException(ApiTexts.STATEMENT_UNREADABLE, innerException: exception);
        }
    }
}
