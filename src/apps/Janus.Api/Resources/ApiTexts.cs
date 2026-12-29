namespace Janus.Api.Resources;

/// <summary>
/// Содержит ключи текстов и указывает службе <c>IStringLocalizer</c> словари с ответами API: <c>ApiTexts.resx</c> на русском языке и <c>ApiTexts.en.resx</c> на английском.
/// </summary>
public sealed class ApiTexts
{
    internal const string ACCOUNT_NAME_REQUIRED = "AccountNameRequired";
    internal const string ACCOUNT_NOT_FOUND = "AccountNotFound";
    internal const string ACCOUNT_HAS_OPERATIONS = "AccountHasOperations";
    internal const string ACCOUNT_HAS_MONEY = "AccountHasMoney";
    internal const string ACCOUNT_BALANCE_NEGATIVE = "AccountBalanceNegative";
    internal const string ACCOUNT_HAS_ASSETS = "AccountHasAssets";
    internal const string ACCOUNT_HAS_TRADES = "AccountHasTrades";
    internal const string TRADE_ACCOUNT_INVALID = "TradeAccountInvalid";
    internal const string TRADE_DATE_INVALID = "TradeDateInvalid";
    internal const string SECURITY_NOT_FOUND = "SecurityNotFound";
    internal const string NOT_ENOUGH_SECURITIES = "NotEnoughSecurities";
    internal const string CREDIT_LIMIT_INVALID = "CreditLimitInvalid";
    internal const string GRACE_PERIOD_INVALID = "GracePeriodInvalid";
    internal const string SAVINGS_RATE_INVALID = "SavingsRateInvalid";
    internal const string SAVINGS_BASIS_FIXED = "SavingsBasisFixed";
    internal const string SAVINGS_LIMIT_INVALID = "SavingsLimitInvalid";
    internal const string BANK_ACCOUNT_DIGITS_INVALID = "BankAccountDigitsInvalid";
    internal const string CONTRACT_NUMBER_INVALID = "ContractNumberInvalid";
    internal const string CONTRACT_NUMBER_TAKEN = "ContractNumberTaken";
    internal const string AMOUNT_INVALID = "AmountInvalid";
    internal const string DATE_REQUIRED = "DateRequired";
    internal const string CATEGORY_KIND_INVALID = "CategoryKindInvalid";
    internal const string CATEGORY_NAME_REQUIRED = "CategoryNameRequired";
    internal const string CATEGORY_EXISTS = "CategoryExists";
    internal const string MCC_INVALID = "MccInvalid";
    internal const string TARGET_ACCOUNT_INVALID = "TargetAccountInvalid";
    internal const string EXTERNAL_ACCOUNT_INVALID = "ExternalAccountInvalid";
    internal const string PERIOD_INVALID = "PeriodInvalid";
    internal const string STATEMENT_UNREADABLE = "StatementUnreadable";
    internal const string STATEMENT_NOT_ALFA_BANK = "StatementNotAlfaBank";
    internal const string STATEMENT_EMPTY = "StatementEmpty";
    internal const string STATEMENT_ROW_INVALID = "StatementRowInvalid";
    internal const string STATEMENT_ACCOUNTS_INVALID = "StatementAccountsInvalid";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="ApiTexts"/>.
    /// </summary>
    public ApiTexts()
    {
    }
}
