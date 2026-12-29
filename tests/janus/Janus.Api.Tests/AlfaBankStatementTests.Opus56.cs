/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс AlfaBankStatement.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Операция читается из строки выписки, пустая последняя строка не мешает.
 * 2. Название операции не содержит города, номеров счетов и служебных полей.
 * 3. Одинаковые операции одного дня различаются, а ключи в разных выписках совпадают.
 * 4. Файл с ошибкой отклоняется целиком, с номером строки.
 * 5. Остальные данные строки сохраняются такими, какими их дал банк.
 * 6. Номер договора и день его заключения читаются из описания.
 */

using Janus.Api.Resources;
using Janus.Api.Statements;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class AlfaBankStatementTests
{
    /*
     * Этот тест проверяет, что все данные операции прочитаны из своих столбцов.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_ReadsOperation()
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Amount = "1234.56" });

        // Act
        StatementOperation operation = AlfaBankStatement.Parse(file).Operations.Single();

        // Assert
        Assert.Equal(
            new StatementOperation(
                operation.Key,
                StatementFile.ACCOUNT,
                OperationKind.Expense,
                new DateOnly(2026, 12, 20),
                1234.56m,
                "5411",
                "MAGAZIN",
                "Продукты",
                false)
            {
                Row = operation.Row,
            },
            operation);
    }

    /*
     * Этот тест проверяет, что остальные данные строки прочитаны без изменений, а описание — целиком.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_ReadsRow()
    {
        // Arrange
        StatementRow row = new() { PostedDate = "22.12.2026", Comment = "к ужину", Cashback = "12.5", Description = @"GOROD\MAGAZIN  &quot;A&quot;" };

        // Act
        StatementOperation operation = AlfaBankStatement.Parse(StatementFile.Create(row)).Operations.Single();

        // Assert
        Assert.Equal(
            new StatementRowText()
            {
                AccountName = StatementFile.ACCOUNT_NAME,
                PostedOn = new DateOnly(2026, 12, 22),
                Currency = "RUR",
                Description = @"GOROD\MAGAZIN ""A""",
                CardName = "Карта",
                CardNumber = "220000******0000",
                Status = "Выполнен",
                Category = "Продукты",
                Cashback = 12.5m,
                CashbackUnit = "Рубли",
                Comment = "к ужину",
            },
            operation.Row);
    }

    /*
     * Этот тест проверяет, какой договор найден в тексте. Слово без номера договором не считается.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Погашение ОД Дог. A1BCDE11A11111111111 от 010224", "A1BCDE11A11111111111", "2024-02-01")]
    [InlineData("для погаш. задолж. по кредитным догов. Дог. ABCDEFGHIJ1234567890 от 150325", "ABCDEFGHIJ1234567890", "2025-03-15")]
    [InlineData("Оплата по договору № 12345-А", "12345-А", null)]
    [InlineData("Возврат средств по дог. N 1234567 от 01.02.2024. Без НДС", "1234567", "2024-02-01")]
    [InlineData("Погашение ОД Дог. NAB0001 от 010224", "NAB0001", "2024-02-01")]
    [InlineData("Погашение ОД Дог. A1BCDE11A11111111111 от 999999", "A1BCDE11A11111111111", null)]
    [InlineData("Оплата по договору аренды", null, null)]
    [InlineData("Между своими счетами", null, null)]
    public void FindContract_ReadsNumberAndDate(string description, string? expectedNumber, string? expectedDate)
    {
        // Arrange
        DateOnly? date = expectedDate is null ? null : DateOnly.ParseExact(expectedDate, "yyyy-MM-dd");

        // Act
        (string? Number, DateOnly? Date) contract = AlfaBankStatement.FindContract(description);

        // Assert
        Assert.Equal((expectedNumber, date), contract);
    }

    /*
     * Этот тест проверяет вид операции: пополнение — доход, списание — расход.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Списание", OperationKind.Expense)]
    [InlineData("Пополнение", OperationKind.Income)]
    public void Parse_ReadsKind(string kind, OperationKind expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Kind = kind });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(expected, statement.Operations.Single().Kind);
    }

    /*
     * Этот тест проверяет код MCC: ведущий ноль восстанавливается, а отсутствие кода допустимо.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("742.0", "0742")]
    [InlineData("5411", "5411")]
    [InlineData(null, null)]
    public void Parse_ReadsMcc(string? mcc, string? expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Mcc = mcc });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(expected, statement.Operations.Single().Mcc);
    }

    /*
     * Этот тест проверяет, что сумма, записанная двоичной дробью, читается с точностью до копеек.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_RestoresAmount_FromBinaryFraction()
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Amount = "1234.5599999999999" });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(1234.56m, statement.Operations.Single().Amount);
    }

    /*
     * Этот тест проверяет, что общие категории банка означают отсутствие категории.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Прочие расходы", null)]
    [InlineData("Пополнения", null)]
    [InlineData(null, null)]
    [InlineData("Транспорт", "Транспорт")]
    public void Parse_IgnoresVagueCategories(string? category, string? expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Category = category });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(expected, statement.Operations.Single().Category);
    }

    /*
     * Этот тест проверяет, что операция, которую банк ещё не провёл, отмечена.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("В обработке", true)]
    [InlineData("Выполнен", false)]
    [InlineData(null, false)]
    public void Parse_MarksPendingOperation(string? status, bool expected)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Status = status });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal(expected, statement.Operations.Single().IsPending);
    }

    /*
     * Этот тест проверяет, что операции в другой валюте не загружаются, но посчитаны.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_CountsForeignOperations()
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow(), new StatementRow() { Currency = "USD" });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Equal((1, 1), (statement.Operations.Count, statement.ForeignCount));
    }

    /*
     * Этот тест проверяет, что две одинаковые покупки за день — разные операции.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_GivesDifferentKeys_ToEqualOperations()
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow(), new StatementRow());

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.NotEqual(statement.Operations[0].Key, statement.Operations[1].Key);
    }

    /*
     * Этот тест проверяет, что ключ операции не зависит от остальных строк выписки.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Parse_GivesSameKey_InAnotherStatement()
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow());
        byte[] later = StatementFile.Create(new StatementRow() { Date = "21.12.2026" }, new StatementRow());

        // Act
        BankStatement statement = AlfaBankStatement.Parse(later);

        // Assert
        Assert.Equal(AlfaBankStatement.Parse(file).Operations[0].Key, statement.Operations[1].Key);
    }

    /*
     * Этот тест проверяет название операции для разных видов описания.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(@"GOROD\MAGAZIN 12", true, "MAGAZIN 12")]
    [InlineData("GOROD/MAGAZIN", true, "MAGAZIN")]
    [InlineData("Оплата за покупки/досуг", false, "Оплата за покупки/досуг")]
    [InlineData(@"220000++++++0000    12345678\RU\GOROD\Bank Iss                 01.12.26 01.12.26      5000.00  RUR MCC6011", true, "Bank Iss")]
    [InlineData("220000++++++0000    P1234567/RU/KIOSK1>GOROD                01.12.26 01.12.26 5000.00       RUR MCC6536", false, "KIOSK1")]
    [InlineData("Перечисление со счета 40817810000000001234 на счет 40817810000000005678", false, "Перечисление")]
    [InlineData("Программа &apos;Кэшбэк&apos;", false, "Программа 'Кэшбэк'")]
    [InlineData("Перевод    между   счетами", false, "Перевод между счетами")]
    [InlineData("", false, null)]
    public void GetTitle_ReturnsReadableText(string description, bool isCard, string? expected)
    {
        // Act
        string? title = AlfaBankStatement.GetTitle(description, isCard);

        // Assert
        Assert.Equal(expected, title);
    }

    /*
     * Этот тест проверяет, что длинное описание помещается в название операции.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetTitle_LimitsLength()
    {
        // Act
        string? title = AlfaBankStatement.GetTitle(new string('а', 200), isCard: false);

        // Assert
        Assert.Equal(BudgetLimits.OPERATION_TITLE_MAX_LENGTH, title?.Length);
    }

    /*
     * Этот тест проверяет, что строка с неверным значением отклоняет файл и названа по номеру.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(nameof(StatementRow.Date), "2026-12-20")]
    [InlineData(nameof(StatementRow.Date), null)]
    [InlineData(nameof(StatementRow.Account), null)]
    [InlineData(nameof(StatementRow.Amount), "0")]
    [InlineData(nameof(StatementRow.Amount), "-5")]
    [InlineData(nameof(StatementRow.Amount), "1.234")]
    [InlineData(nameof(StatementRow.Amount), "сто")]
    [InlineData(nameof(StatementRow.Currency), null)]
    [InlineData(nameof(StatementRow.Mcc), "54111")]
    [InlineData(nameof(StatementRow.Kind), "Иное")]
    public void Parse_NamesRow_WhenValueIsInvalid(string property, string? value)
    {
        // Arrange
        StatementRow invalid = new();
        typeof(StatementRow).GetProperty(property)!.SetValue(invalid, value);
        byte[] file = StatementFile.Create(new StatementRow(), invalid);

        // Act
        StatementFormatException exception = Assert.Throws<StatementFormatException>(() => AlfaBankStatement.Parse(file));

        // Assert
        Assert.Equal((ApiTexts.STATEMENT_ROW_INVALID, 3), (exception.TextKey, exception.Row));
    }

    /*
     * Этот тест проверяет причину отказа для файла, который не является выпиской с операциями.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("text", ApiTexts.STATEMENT_UNREADABLE)]
    [InlineData("zip", ApiTexts.STATEMENT_UNREADABLE)]
    [InlineData("sheet", ApiTexts.STATEMENT_NOT_ALFA_BANK)]
    [InlineData("empty", ApiTexts.STATEMENT_EMPTY)]
    public void Parse_NamesReason_WhenFileIsNotStatement(string kind, string expected)
    {
        // Arrange
        byte[] file = kind switch
        {
            "text" => "Дата;Сумма"u8.ToArray(),
            "zip" => StatementFile.Create(new StatementRow())[..^200],
            "sheet" => StatementFile.CreateSheet(["Дата", "Итого"], ["20.12.2026", "5"]),
            _ => StatementFile.Create(),
        };

        // Act
        StatementFormatException exception = Assert.Throws<StatementFormatException>(() => AlfaBankStatement.Parse(file));

        // Assert
        Assert.Equal(expected, exception.TextKey);
    }
}
