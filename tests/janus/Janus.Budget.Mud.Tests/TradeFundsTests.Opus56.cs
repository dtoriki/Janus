/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс TradeFunds.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Сколько денег не хватает на новую покупку вместе с комиссией.
 * 2. Прежние суммы изменяемой сделки не учитываются дважды.
 * 3. Сделка, которая не уменьшает деньги счёта, не вызывает предупреждения.
 */

using System.Globalization;
using Janus.Budget.Contracts;

namespace Janus.Budget.Mud.Tests;

public partial class TradeFundsTests
{
    /*
     * Этот тест проверяет нехватку денег для новой сделки на счёте, где свободно 1000 рублей.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(TradeKind.Buy, "900", "100", true, "0")]
    [InlineData(TradeKind.Buy, "900", "101", true, "1")]
    [InlineData(TradeKind.Buy, "2500", "0", true, "1500")]
    [InlineData(TradeKind.Buy, "2500", "0", false, "0")]
    [InlineData(TradeKind.Sell, "2500", "10", true, "0")]
    [InlineData(TradeKind.Sell, "10", "1050", true, "40")]
    public void GetShortage_ReturnsMissingMoney_ForNewTrade(TradeKind kind, string amount, string fee, bool affectsMoney, string expected)
    {
        // Act
        decimal shortage = TradeFunds.GetShortage(1000m, null, kind, Read(amount), Read(fee), affectsMoney);

        // Assert
        Assert.Equal(Read(expected), shortage);
    }

    /*
     * Этот тест проверяет, что деньги, уже потраченные изменяемой покупкой, считаются доступными для неё.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, "1500", "0")]
    [InlineData(true, "1600", "90")]
    [InlineData(false, "1500", "500")]
    public void GetShortage_ReturnsMoneyOfPreviousPurchase(bool affectedMoney, string amount, string expected)
    {
        // Arrange
        TradeDetails previous = CreateTrade(TradeKind.Buy, 500m, 10m, affectedMoney);

        // Act
        decimal shortage = TradeFunds.GetShortage(1000m, previous, TradeKind.Buy, Read(amount), 0m, affectsMoney: true);

        // Assert
        Assert.Equal(Read(expected), shortage);
    }

    /*
     * Этот тест проверяет, что на счёте, где уже не хватает денег, продажа не вызывает предупреждения.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void GetShortage_ReturnsZero_WhenSaleReducesDebt()
    {
        // Act
        decimal shortage = TradeFunds.GetShortage(-1000m, null, TradeKind.Sell, 300m, 0m, affectsMoney: true);

        // Assert
        Assert.Equal(0m, shortage);
    }

    private static TradeDetails CreateTrade(TradeKind kind, decimal amount, decimal fee, bool affectsMoney)
    {
        SecurityDetails security = new(Guid.NewGuid(), "SBER", "Сбербанк", SecurityKind.Share);

        return new TradeDetails(Guid.NewGuid(), kind, new DateOnly(2026, 12, 28), security, 1, amount, fee, affectsMoney);
    }

    private static decimal Read(string text)
    {
        return decimal.Parse(text, CultureInfo.InvariantCulture);
    }
}
