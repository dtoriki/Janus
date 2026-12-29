/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс AlfaBankStatement: строка выписки без описания операции.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Поступление и списание с пустой ячейкой «Описание операции» читаются, название у операции не появляется.
 */

using Janus.Api.Statements;

namespace Janus.Api.Tests;

public partial class EmptyDescriptionTests
{
    /*
     * Этот тест проверяет, что пустое описание не мешает прочитать строку.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Пополнение")]
    [InlineData("Списание")]
    public void Parse_ReadsRow_WithoutDescription(string kind)
    {
        // Arrange
        byte[] file = StatementFile.Create(new StatementRow() { Kind = kind, Description = null });

        // Act
        BankStatement statement = AlfaBankStatement.Parse(file);

        // Assert
        Assert.Null(statement.Operations.Single().Title);
    }
}
