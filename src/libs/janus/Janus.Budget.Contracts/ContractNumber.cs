namespace Janus.Budget.Contracts;

/// <summary>
/// Номер договора с банком: буквы, цифры, дефис, косая черта и подчёркивание, среди них хотя бы одна цифра.
/// </summary>
public static class ContractNumber
{
    /// <summary>
    /// Наименьшая длина номера.
    /// </summary>
    public const int MIN_LENGTH = 5;

    /// <summary>
    /// Проверяет, что строка может быть номером договора. Его наибольшая длина — <see cref="BudgetLimits.CONTRACT_NUMBER_MAX_LENGTH"/>.
    /// </summary>
    /// <param name="value">Проверяемая строка.</param>
    /// <returns><see langword="true"/>, если строка похожа на номер договора, иначе <see langword="false"/>.</returns>
    public static bool IsValid(string? value)
    {
        return value?.Length is >= MIN_LENGTH and <= BudgetLimits.CONTRACT_NUMBER_MAX_LENGTH
            && value.Any(char.IsAsciiDigit)
            && value.All(symbol => char.IsLetterOrDigit(symbol) || symbol is '-' or '/' or '_');
    }
}
