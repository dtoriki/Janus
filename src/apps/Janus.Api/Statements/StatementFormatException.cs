namespace Janus.Api.Statements;

// Файл нельзя разобрать как выписку. TextKey — ключ текста с причиной, Row — номер строки файла, если дело в ней.
internal sealed class StatementFormatException : Exception
{
    public string TextKey { get; }

    public int? Row { get; }

    public StatementFormatException(string textKey, int? row = null, Exception? innerException = null)
        : base($"Выписка не разобрана: {textKey}, строка {row?.ToString() ?? "не определена"}.", innerException)
    {
        TextKey = textKey;
        Row = row;
    }
}
