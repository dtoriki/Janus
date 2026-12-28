using System.Globalization;
using System.Text.RegularExpressions;
using Janus.Budget.Contracts;

namespace Janus.Api.Services;

/*
 * Разбирает текст поиска. Регистр и различие «е» и «ё» не важны.
 * Слово-число ищется и в тексте, и в сумме: «349» находит суммы от 349,00 до 349,99, «349,9» — от 349,90 до 349,99.
 */
internal static partial class SearchText
{
    // Знак и валюта попадают в текст, если сумму скопировали со страницы.
    private const string AMOUNT_SIGNS = "+-\u2212₽";

    public static string[] SplitWords(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string compact = ThousandsRegex().Replace(text, match => string.Concat(match.Value.Where(char.IsAsciiDigit)));

        return compact
            .ToLowerInvariant()
            .Replace('ё', 'е')
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Trim(AMOUNT_SIGNS.ToCharArray()).Length > 0)
            .Distinct()
            .ToArray();
    }

    // Возвращает границы суммы (верхняя не входит) либо null, если слово не сумма.
    public static (decimal From, decimal To)? FindAmounts(string word)
    {
        ArgumentNullException.ThrowIfNull(word);

        string number = word.Trim(AMOUNT_SIGNS.ToCharArray()).Replace(',', '.');
        if (!AmountRegex().IsMatch(number)
            || !decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal amount)
            || amount > BudgetLimits.AMOUNT_MAX)
        {
            return null;
        }

        int dot = number.IndexOf('.');
        decimal step = (dot < 0 ? 0 : number.Length - dot - 1) switch
        {
            0 => 1m,
            1 => 0.1m,
            _ => 0.01m,
        };

        return (amount, amount + step);
    }

    // Число с разделителями тысяч: «1 500», «1,500».
    [GeneratedRegex(@"(?<![\d.,])\d{1,3}(?:[\s.,]\d{3})+(?!\d)")]
    private static partial Regex ThousandsRegex();

    [GeneratedRegex(@"^\d+(?:\.\d{1,2})?$")]
    private static partial Regex AmountRegex();
}
