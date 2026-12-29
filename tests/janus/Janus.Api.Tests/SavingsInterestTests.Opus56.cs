/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс SavingsInterest.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Проценты на ежедневный остаток: день пополнения не учитывается, снятие действует со следующего дня.
 * 2. Проценты на наименьший остаток за месяц, в том числе у нового и пустовавшего счёта.
 * 3. Предельная сумма: сверх неё действует базовая ставка.
 * 4. Високосный год.
 */

using System.Globalization;
using Janus.Api.Services;
using Janus.Budget.Contracts;

namespace Janus.Api.Tests;

public partial class SavingsInterestTests
{
    /*
     * Этот тест проверяет проценты за декабрь 2026 года по ставке 10 %. Изменения остатка заданы днём и суммой.
     * В году 365 дней, поэтому 36 500 рублей приносят 10 рублей в день.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(InterestBasis.DailyBalance, 36500, "", 310)]
    [InlineData(InterestBasis.DailyBalance, 0, "12-01:36500", 300)]
    [InlineData(InterestBasis.DailyBalance, 0, "12-31:36500", 0)]
    [InlineData(InterestBasis.DailyBalance, 36500, "12-10:-36500", 100)]
    [InlineData(InterestBasis.DailyBalance, 0, "11-15:36500 12-10:36500", 520)]
    [InlineData(InterestBasis.DailyBalance, -100, "", 0)]
    [InlineData(InterestBasis.MonthlyMinimum, 36500, "", 310)]
    [InlineData(InterestBasis.MonthlyMinimum, 73000, "12-10:-36500", 310)]
    [InlineData(InterestBasis.MonthlyMinimum, 36500, "12-10:36500", 310)]
    [InlineData(InterestBasis.MonthlyMinimum, 36500, "12-10:-36500", 0)]
    [InlineData(InterestBasis.MonthlyMinimum, 0, "12-10:36500", 210)]
    [InlineData(InterestBasis.MonthlyMinimum, 36500, "11-20:-36500 12-10:36500", 210)]
    [InlineData(InterestBasis.MonthlyMinimum, 36500, "11-30:-36500 12-10:36500", 0)]
    [InlineData(InterestBasis.MonthlyMinimum, 0, "", 0)]
    public void Calculate_ReturnsInterest(InterestBasis basis, int openingBalance, string changes, int expected)
    {
        // Act
        decimal interest = SavingsInterest.Calculate(basis, openingBalance, ParseChanges(changes), new DateOnly(2026, 12, 1), 10m, null, null);

        // Assert
        Assert.Equal(expected, interest);
    }

    /*
     * Этот тест проверяет, что повышенная ставка действует только до предельной суммы.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(InterestBasis.DailyBalance)]
    [InlineData(InterestBasis.MonthlyMinimum)]
    public void Calculate_UsesBaseRate_AboveLimit(InterestBasis basis)
    {
        // Act
        decimal interest = SavingsInterest.Calculate(basis, 73000m, [], new DateOnly(2026, 12, 1), 10m, 36500m, 5m);

        // Assert
        Assert.Equal(465m, interest);
    }

    /*
     * Этот тест проверяет, что в високосном году 366 дней.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Calculate_UsesLeapYear()
    {
        // Act
        decimal interest = SavingsInterest.Calculate(InterestBasis.DailyBalance, 36600m, [], new DateOnly(2028, 2, 1), 10m, null, null);

        // Assert
        Assert.Equal(290m, interest);
    }

    private static BalanceChange[] ParseChanges(string changes)
    {
        return changes
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(text => text.Split(':'))
            .Select(change => new BalanceChange()
            {
                Date = DateOnly.Parse($"2026-{change[0]}", CultureInfo.InvariantCulture),
                Amount = decimal.Parse(change[1], CultureInfo.InvariantCulture),
            })
            .ToArray();
    }
}
