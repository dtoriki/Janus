using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Mud;

namespace Janus.Budget.Mud;

/// <summary>
/// Выводит и читает суммы в рублях по правилам языка страницы. Если значения скрыты, вместо суммы выводит <see cref="JanusMask.MASK"/>.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class MoneyText
{
    private const char MINUS = '\u2212';
    private const string KEYPAD_POINT = ".";
    private const string CURRENCY = "\u00a0₽";

    private readonly JanusMask _mask;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="MoneyText"/>.
    /// </summary>
    /// <param name="mask">Маска чувствительных данных.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="mask"/> равен <see langword="null"/>.</exception>
    public MoneyText(JanusMask mask)
    {
        ArgumentNullException.ThrowIfNull(mask);

        _mask = mask;
    }

    /// <summary>
    /// Выводит сумму со знаком рубля. Копейки показаны, только если они есть.
    /// </summary>
    /// <param name="amount">Сумма.</param>
    /// <returns>Текст вида <c>1 250 ₽</c>.</returns>
    public string Format(decimal amount)
    {
        return _mask.Protect((amount < 0 ? MINUS.ToString() : string.Empty) + FormatInput(Math.Abs(amount)) + CURRENCY);
    }

    /// <summary>
    /// Выводит изменение остатка: знак стоит и у прибавки, и у убыли.
    /// </summary>
    /// <param name="amount">Изменение.</param>
    /// <returns>Текст вида <c>+1 250 ₽</c>.</returns>
    public string FormatChange(decimal amount)
    {
        return amount > 0 ? _mask.Protect("+" + Format(amount)) : Format(amount);
    }

    /// <summary>
    /// Выводит цену одной бумаги. У дешёвых бумаг показаны и доли копейки. Маску не учитывает: биржевая цена известна всем.
    /// </summary>
    /// <param name="price">Цена в рублях.</param>
    /// <returns>Цена с разделителями тысяч и знаком рубля.</returns>
    public static string FormatPrice(decimal price)
    {
        return price.ToString("#,0.00######", CultureInfo.CurrentCulture) + CURRENCY;
    }

    /// <summary>
    /// Выводит изменение в процентах со знаком. Маску не учитывает: доля не выдаёт сумму.
    /// </summary>
    /// <param name="share">Изменение в долях: 0,05 — это 5 процентов.</param>
    /// <returns>Проценты с одним знаком после запятой.</returns>
    public static string FormatShareChange(decimal share)
    {
        decimal percent = decimal.Round(share * 100, 1);
        string sign = percent switch
        {
            > 0 => "+",
            < 0 => MINUS.ToString(),
            _ => string.Empty,
        };

        return sign + Math.Abs(percent).ToString("0.#", CultureInfo.CurrentCulture) + "\u00a0%";
    }

    /// <summary>
    /// Выводит сумму без знака рубля.
    /// </summary>
    /// <param name="amount">Сумма.</param>
    /// <returns>Текст вида <c>1 250,50</c>.</returns>
    public string FormatNumber(decimal amount)
    {
        return _mask.Protect(FormatInput(amount));
    }

    /// <summary>
    /// Выводит сумму для поля ввода, без знака рубля. Маску не учитывает: значение скрывает само поле.
    /// </summary>
    /// <param name="amount">Сумма.</param>
    /// <returns>Текст вида <c>1 250,50</c>.</returns>
    public static string FormatInput(decimal amount)
    {
        return amount.ToString(decimal.Truncate(amount) == amount ? "N0" : "N2", CultureInfo.CurrentCulture);
    }

    /// <summary>
    /// Читает сумму, введённую пользователем, по правилам языка страницы. Пробелы не важны.
    /// Если язык отделяет тысячи пробелом, копейки отделяет запятая или точка.
    /// </summary>
    /// <param name="text">Введённый текст.</param>
    /// <param name="amount">Сумма либо 0, если текст прочитать не удалось.</param>
    /// <returns>
    /// <see langword="true"/>, если текст — сумма не больше <see cref="BudgetLimits.AMOUNT_MAX"/> с точностью до копеек.
    /// Для пустого текста — <see langword="false"/>.
    /// </returns>
    public static bool TryParse([NotNullWhen(true)] string? text, out decimal amount)
    {
        string digits = Normalize(text);

        bool isParsed = decimal.TryParse(
            digits,
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture,
            out amount);

        if (isParsed && Math.Abs(amount) <= BudgetLimits.AMOUNT_MAX && amount.Scale <= BudgetLimits.AMOUNT_SCALE)
        {
            return true;
        }

        amount = 0;

        return false;
    }

    /*
     * Приводит сумму к виду с точкой перед копейками. Знаки тысяч и копеек и размер групп задаёт культура.
     * Для неверных групп тысяч возвращает пустой текст: угадывать, что имел в виду пользователь, нельзя.
     */
    private static string Normalize(string? text)
    {
        NumberFormatInfo format = CultureInfo.CurrentCulture.NumberFormat;
        string compact = string.Concat((text ?? string.Empty).Where(symbol => !char.IsWhiteSpace(symbol))).Replace(MINUS, '-');

        // Исключение из правил культуры: на цифровой клавиатуре бывает только точка. Если тысячи отделяет пробел, спутать её не с чем.
        if (string.IsNullOrWhiteSpace(format.NumberGroupSeparator))
        {
            compact = compact.Replace(KEYPAD_POINT, format.NumberDecimalSeparator);
        }

        int point = compact.IndexOf(format.NumberDecimalSeparator, StringComparison.Ordinal);
        string whole = point < 0 ? compact : compact[..point];
        string fraction = point < 0 ? string.Empty : $".{compact[(point + format.NumberDecimalSeparator.Length)..]}";
        string[] groups = whole.TrimStart('-').Split(format.NumberGroupSeparator);
        if (groups.Length > 1 && !AreGroupsValid(groups, format.NumberGroupSizes))
        {
            return string.Empty;
        }

        return whole.Replace(format.NumberGroupSeparator, string.Empty) + fraction;
    }

    /*
     * Размеры групп культура перечисляет справа налево, последний размер повторяется.
     * Ноль впереди означает, что знаком тысяч отделили копейки: «0,500».
     */
    private static bool AreGroupsValid(string[] groups, int[] sizes)
    {
        if (sizes.Length == 0 || groups[0].StartsWith('0'))
        {
            return false;
        }

        int[] expected = groups.Select((_, index) => sizes[Math.Min(groups.Length - 1 - index, sizes.Length - 1)]).ToArray();
        bool isFirstValid = groups[0].Length > 0 && (expected[0] == 0 || groups[0].Length <= expected[0]);

        return isFirstValid && groups.Skip(1).Zip(expected.Skip(1)).All(pair => pair.First.Length == pair.Second);
    }
}
