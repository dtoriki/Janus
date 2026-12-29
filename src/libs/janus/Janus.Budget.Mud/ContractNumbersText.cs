using Janus.Budget.Contracts;

namespace Janus.Budget.Mud;

/*
 * Номера договоров в одном поле ввода. Между ними стоят запятые, пробелы или точки с запятой, а знак номера, скопированный вместе с ними, отбрасывается.
 */
internal static class ContractNumbersText
{
    private const string SEPARATOR = ", ";

    private static readonly char[] _separators = [',', ';', ' ', '\u00a0', '\t', '\r', '\n', '№'];

    public static string Format(IReadOnlyList<string>? numbers)
    {
        return string.Join(SEPARATOR, numbers ?? []);
    }

    public static string[] Parse(string? text)
    {
        return (text ?? string.Empty)
            .Split(_separators, StringSplitOptions.RemoveEmptyEntries)
            .Where(number => number != "N")
            .Distinct()
            .ToArray();
    }

    public static bool IsValid(string? text)
    {
        string[] numbers = Parse(text);

        return numbers.Length <= BudgetLimits.ACCOUNT_CONTRACTS_MAX_COUNT && numbers.All(ContractNumber.IsValid);
    }
}
