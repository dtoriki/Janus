namespace Janus.Budget.Contracts;

/// <summary>
/// Ограничения на данные бюджета, общие для API и форм ввода.
/// </summary>
public static class BudgetLimits
{
    /// <summary>
    /// Наибольшая длина названия счёта.
    /// </summary>
    public const int ACCOUNT_NAME_MAX_LENGTH = 40;

    /// <summary>
    /// Наибольшее число последних цифр номера счёта в банке.
    /// </summary>
    public const int BANK_ACCOUNT_DIGITS_MAX_LENGTH = 4;

    /// <summary>
    /// Число цифр в полном номере банковского счёта.
    /// </summary>
    public const int BANK_ACCOUNT_NUMBER_LENGTH = 20;

    /// <summary>
    /// Наибольшая длина беспроцентного периода, в днях.
    /// </summary>
    public const int GRACE_MAX_DAYS = 730;

    /// <summary>
    /// Наибольшая длина названия категории.
    /// </summary>
    public const int CATEGORY_NAME_MAX_LENGTH = 40;

    /// <summary>
    /// Наибольшая длина названия операции.
    /// </summary>
    public const int OPERATION_TITLE_MAX_LENGTH = 80;

    /// <summary>
    /// Наибольшее число операций в одном ответе.
    /// </summary>
    public const int OPERATIONS_PAGE_MAX_SIZE = 200;

    /// <summary>
    /// Наибольшая длина текста, по которому ищут операции.
    /// </summary>
    public const int SEARCH_TEXT_MAX_LENGTH = 100;

    /// <summary>
    /// Наибольшее число дней в отчёте об остатках.
    /// </summary>
    public const int BALANCE_MAX_DAYS = 366;

    /// <summary>
    /// Наибольшее число бумаг в одной сделке.
    /// </summary>
    public const int TRADE_QUANTITY_MAX = 1_000_000_000;

    /// <summary>
    /// Наибольшее число бумаг в ответе на поиск.
    /// </summary>
    public const int SECURITIES_PAGE_MAX_SIZE = 50;

    /// <summary>
    /// Наибольшее число точек в истории стоимости счёта. Если дней в периоде больше, точки стоят через равное число дней.
    /// </summary>
    public const int VALUE_HISTORY_MAX_POINTS = 366;

    /// <summary>
    /// За сколько дней до первой сделки известны цены бумаги. Этого хватает, чтобы показать год до неё.
    /// </summary>
    public const int PRICE_HISTORY_LEAD_DAYS = 366;

    /// <summary>
    /// Наибольший размер файла выписки, в байтах.
    /// </summary>
    public const int STATEMENT_MAX_SIZE = 5 * 1024 * 1024;

    /// <summary>
    /// Наибольшая длина описания и комментария в строке выписки. Более длинный текст обрезается.
    /// </summary>
    public const int STATEMENT_TEXT_MAX_LENGTH = 1000;

    /// <summary>
    /// Наибольшая длина остальных текстов в строке выписки. Более длинный текст обрезается.
    /// </summary>
    public const int STATEMENT_NAME_MAX_LENGTH = 100;

    /// <summary>
    /// Наибольшая длина номера договора.
    /// </summary>
    public const int CONTRACT_NUMBER_MAX_LENGTH = 40;

    /// <summary>
    /// Наибольшее число договоров у одного счёта.
    /// </summary>
    public const int ACCOUNT_CONTRACTS_MAX_COUNT = 20;

    /// <summary>
    /// Число знаков после запятой в процентной ставке.
    /// </summary>
    public const int RATE_SCALE = 2;

    /// <summary>
    /// Наибольшая ставка в процентах годовых.
    /// </summary>
    public const decimal RATE_MAX = 100m;

    /// <summary>
    /// Число знаков после запятой в сумме.
    /// </summary>
    public const int AMOUNT_SCALE = 2;

    /// <summary>
    /// Наибольшая сумма одной операции или начального остатка.
    /// </summary>
    public const decimal AMOUNT_MAX = 999_999_999.99m;
}
