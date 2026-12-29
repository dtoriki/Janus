/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс OperationFacts.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Пустые данные не показаны, а день проводки показан, только если он другой.
 * 2. Договор, кэшбэк, карта и номер счёта записаны так, как их читают.
 * 3. Остаток до и после операции, в том числе долг кредитного счёта.
 * 4. Источник операции.
 */

using System.Globalization;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud.Tests;

public partial class OperationFactsTests
{
    private static readonly DateOnly _date = new(2026, 12, 20);

    private static readonly StatementRecord _record = new(Guid.Empty, OperationKind.Expense, _date, 1840m) { Currency = "RUR" };

    private static readonly OperationDetails _operation = new(Guid.Empty, OperationKind.Expense, _date, 1840m, Guid.Empty, null, "Продукты", "5411", "MAGAZIN");

    /*
     * Этот тест проверяет, что у строки без данных банка показаны только счёт, вид и сумма.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetRecord_SkipsEmptyFacts()
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetRecord(localizer, JanusMask.Visible, _record, _operation, "Дебетовая", []);

        // Assert
        Assert.Equal([("Счёт", "Дебетовая"), ("Вид", "Списание"), ("Сумма", "1 840,00 RUR")], facts.Select(fact => (fact.Label, Clean(fact.Value))));
    }

    /*
     * Этот тест проверяет дни строки: они показаны, только если отличаются от дня операции и друг от друга.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(20, 20, "")]
    [InlineData(20, 22, "Дата проводки: 22 декабря 2026")]
    [InlineData(21, 21, "Дата: 21 декабря 2026")]
    public void GetRecord_ReturnsDates_WhenDifferent(int day, int postedDay, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        StatementRecord record = _record with { Date = new DateOnly(2026, 12, day), PostedOn = new DateOnly(2026, 12, postedDay) };

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetRecord(localizer, JanusMask.Visible, record, _operation, "Дебетовая", []);

        // Assert
        Assert.Equal(expected, string.Join("; ", facts.Where(fact => fact.Label.StartsWith("Дата", StringComparison.Ordinal)).Select(fact => $"{fact.Label}: {fact.Value}")));
    }

    /*
     * Этот тест проверяет запись остальных данных банка.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Счёт", "Текущий счёт, 40817 810 0 0000 0001234")]
    [InlineData("Карта", "Карта, 220000******0000")]
    [InlineData("Кэшбэк", "12,50 ₽")]
    [InlineData("Договор", "ABC0000001 от 1 февраля 2024")]
    [InlineData("Описание", "Погашение")]
    public void GetRecord_ReturnsBankData(string label, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        StatementRecord record = _record with
        {
            AccountName = "Текущий счёт",
            AccountNumber = "40817810000000001234",
            CardName = "Карта",
            CardNumber = "220000******0000",
            Cashback = 12.5m,
            CashbackUnit = "Рубли",
            ContractNumber = "ABC0000001",
            ContractDate = new DateOnly(2024, 2, 1),
            Description = "Погашение",
        };

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetRecord(localizer, JanusMask.Visible, record, _operation, "Дебетовая", []);

        // Assert
        Assert.Equal(expected, Clean(facts.Single(fact => fact.Label == label).Value));
    }

    /*
     * Этот тест проверяет, что маска скрывает номера, сумму, договор и тексты банка, а название счёта и карты, статус и категорию оставляет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Счёт", "Текущий счёт, ••••")]
    [InlineData("Карта", "Карта, ••••")]
    [InlineData("Сумма", "••••")]
    [InlineData("Кэшбэк", "••••")]
    [InlineData("Договор", "•••• от 1 февраля 2024")]
    [InlineData("Описание", "••••")]
    [InlineData("Комментарий", "••••")]
    [InlineData("Статус", "Выполнен")]
    [InlineData("Категория банка", "Прочее")]
    public void GetRecord_HidesSensitiveData_WhenMasked(string label, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        StatementRecord record = _record with
        {
            AccountName = "Текущий счёт",
            AccountNumber = "40817810000000001234",
            CardName = "Карта",
            CardNumber = "220000******0000",
            Status = "Выполнен",
            Category = "Прочее",
            Cashback = 12.5m,
            CashbackUnit = "Рубли",
            Comment = "Ивану",
            ContractNumber = "ABC0000001",
            ContractDate = new DateOnly(2024, 2, 1),
            Description = "Погашение",
        };

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetRecord(localizer, JanusMask.Hidden, record, _operation, "Дебетовая", []);

        // Assert
        Assert.Equal(expected, Clean(facts.Single(fact => fact.Label == label).Value));
    }

    /*
     * Этот тест проверяет, что маска скрывает остаток до и после операции.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(-40000, -28000, true, "долг •••• → ••••")]
    [InlineData(1000, 700, false, "•••• → ••••")]
    public void GetBalance_HidesStep_WhenMasked(int before, int after, bool isCredit, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        string text = OperationFacts.GetBalance(localizer, JanusMask.Hidden, new BalanceStep(before, after), isCredit);

        // Assert
        Assert.Equal(expected, Clean(text));
    }

    /*
     * Этот тест проверяет, что MCC банка показан, только если в операции записан другой.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("5411", false)]
    [InlineData("5812", true)]
    public void GetRecord_ReturnsMcc_WhenDifferent(string mcc, bool expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetRecord(localizer, JanusMask.Visible, _record with { Mcc = mcc }, _operation, "Дебетовая", []);

        // Assert
        Assert.Equal(expected, facts.Any(fact => fact.Label == "MCC"));
    }

    /*
     * Этот тест проверяет остаток до и после операции. Слово «долг» не повторяется, если долг был и остался.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(-40000, -28000, true, "долг 40 000 → 28 000 ₽")]
    [InlineData(-100, 50, true, "долг 100 ₽ → 50 ₽")]
    [InlineData(1000, 700, false, "1 000 ₽ → 700 ₽")]
    public void GetBalance_ReturnsStep(int before, int after, bool isCredit, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        string text = OperationFacts.GetBalance(localizer, JanusMask.Visible, new BalanceStep(before, after), isCredit);

        // Assert
        Assert.Equal(expected, Clean(text));
    }

    /*
     * Этот тест проверяет источник: операция без строк банка введена вручную.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, "Альфа-Банк, 28 декабря 2026, 20:01")]
    [InlineData(false, "Введено вручную, 28 декабря 2026, 20:01")]
    public void GetSource_ReturnsOriginAndTime(bool isImported, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");
        DateTimeOffset time = new(new DateTime(2026, 12, 28, 20, 1, 0, DateTimeKind.Local));
        OperationCard card = new(
            _operation, time, new BalanceStep(0, 0), null, isImported ? [_record] : [], isImported ? Bank.AlfaBank : null, false, null, []);

        // Act
        string source = OperationFacts.GetSource(localizer, card);

        // Assert
        Assert.Equal(expected, source);
    }

    /*
     * Этот тест проверяет собственные данные операции: категорию и код с названием, если он есть в справочнике.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetOwn_ReturnsCategoryAndMcc()
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer("ru");

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetOwn(localizer, JanusMask.Visible, _operation, []);

        // Assert
        Assert.Equal([("Моя категория", "Продукты"), ("MCC", "5411")], facts);
    }

    /*
     * Этот тест проверяет, что перевод на кредитный счёт сверх долга показан двумя суммами, а остальные переводы — без них.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 10000, "Погашение 10 000 ₽, Пополнение 30 000 ₽")]
    [InlineData("en", 10000, "Repayment 10,000 ₽, Top-up 30,000 ₽")]
    [InlineData("ru", 40000, "")]
    [InlineData("ru", 0, "")]
    public void GetOwn_SplitsTransferOverDebt(string language, int repaid, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(language);
        OperationDetails transfer = new(Guid.Empty, OperationKind.Transfer, _date, 40000m, Guid.Empty, Guid.Empty, null, null, null) { Repaid = repaid };

        // Act
        (string Label, string Value)[] facts = OperationFacts.GetOwn(localizer, JanusMask.Visible, transfer, []);

        // Assert
        Assert.Equal(expected, Clean(string.Join(", ", facts.Select(fact => $"{fact.Label} {fact.Value}"))));
    }

    // Неразрывные пробелы заменены обычными.
    private static string Clean(string text)
    {
        return text.Replace('\u00a0', ' ').Replace('\u202f', ' ');
    }

    private static IStringLocalizer CreateLocalizer(string language)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;

        return new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .BuildServiceProvider()
            .GetRequiredService<IStringLocalizer<BudgetMudTexts>>();
    }
}
