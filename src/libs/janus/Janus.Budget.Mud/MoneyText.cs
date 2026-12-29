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
    /// Читает сумму, введённую пользователем. Пробелы не важны, копейки отделяет запятая или точка.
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

        if (isParsed && Math.Abs(amount) <= BudgetLimits.AMOUNT_MAX && decimal.Round(amount, BudgetLimits.AMOUNT_SCALE) == amount)
        {
            return true;
        }

        amount = 0;

        return false;
    }

    // Последний разделитель отделяет копейки. Если он повторяется или за ним ровно три цифры, это разделитель тысяч.
    private static string Normalize(string? text)
    {
        string compact = string.Concat((text ?? string.Empty).Where(symbol => !char.IsWhiteSpace(symbol))).Replace(MINUS, '-');
        int last = compact.LastIndexOfAny([',', '.']);
        if (last < 0)
        {
            return compact;
        }

        string whole = compact[..last];
        string fraction = compact[(last + 1)..];
        bool isGrouping = fraction.Length == 3 && whole.Trim('-', '0').Length > 0 && !whole.Contains(compact[last] == ',' ? '.' : ',');
        whole = whole.Replace(",", string.Empty).Replace(".", string.Empty);

        return isGrouping ? whole + fraction : $"{whole}.{fraction}";
    }
}
