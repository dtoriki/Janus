/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются классы накопительных счетов: SavingsAccountInput, AccountKindInputs, ImportAccountChoice,
 * подписи BudgetLabels и компоненты SavingsFields и SavingsSummary.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Вид и способ начисления подставлены по счёту или по выписке, а если их не узнать, способ выбирает пользователь.
 * 2. Условия с ошибкой сохранить нельзя.
 * 3. Запрос, который уходит на сервер.
 * 4. Подпись счёта в списке на двух языках.
 * 5. У созданного счёта способ начисления показан текстом.
 * 6. Итоги процентов на странице счёта.
 */

using System.Globalization;
using System.Net;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Budget.Mud.Resources;
using Janus.Mud;
using Janus.Mud.Tests;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Janus.Budget.Mud.Tests;

public partial class SavingsAccountsTests
{
    private static readonly DateOnly _today = new(2026, 12, 28);
    private static readonly SavingsAccountDetails _account = new(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Копилка", 0m, 60000m)
    {
        Basis = InterestBasis.MonthlyMinimum,
        CurrentRate = 8.75m,
        LastPayment = new InterestPayment(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), 512.4m, 8.75m),
        InterestTotal = 6180m,
        ExpectedInterest = 540m,
    };

    /*
     * Этот тест проверяет, что форма существующего счёта открывается с его видом и условиями.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void AccountKindInputs_KeepTermsOfAccount()
    {
        // Arrange
        AccountKindInputs inputs = new(_account with { Rate = 15m, RateLimit = 1000m, BaseRate = 7m });

        // Act
        SaveAccountRequest request = inputs.Selected.CreateRequest(0m, _today);

        // Assert
        Assert.Equal(new SaveSavingsAccountRequest() { Basis = InterestBasis.MonthlyMinimum, Rate = 15m, RateLimit = 1000m, BaseRate = 7m }, request);
    }

    /*
     * Этот тест проверяет, что способ начисления нового счёта взят из выписки, а если его там нет, загрузить счёт без выбора нельзя.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(InterestBasis.DailyBalance, false)]
    [InlineData(InterestBasis.MonthlyMinimum, false)]
    [InlineData(null, true)]
    public void ImportAccountChoice_TakesBasisFromStatement(InterestBasis? basis, bool isInvalid)
    {
        // Arrange
        SaveSavingsAccountRequest? settings = basis is null ? null : new() { Basis = basis.Value };
        StatementAccount source = new("40817810000000001234", "Счёт", 1, 100m, 0m, null, AccountKinds.SAVINGS, settings);

        // Act
        ImportAccountChoice choice = new(source, []) { Amount = 100m };

        // Assert
        Assert.Equal((basis, isInvalid), (((SavingsAccountInput)choice.Kind).Basis, choice.IsInvalid));
    }

    /*
     * Этот тест проверяет, какие условия можно сохранить.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(null, null, null, false)]
    [InlineData("8,75", null, null, false)]
    [InlineData("8.75 %", null, null, false)]
    [InlineData("15", 1000, "7", false)]
    [InlineData("15", 0, null, false)]
    [InlineData("0", null, null, true)]
    [InlineData("101", null, null, true)]
    [InlineData("много", null, null, true)]
    [InlineData("15", 1000, null, true)]
    [InlineData("15", null, "7", true)]
    [InlineData("15", -1, null, true)]
    [InlineData(null, null, "7", false)]
    public void IsInvalid_ChecksTerms(string? rate, int? limit, string? baseRate, bool expected)
    {
        // Arrange
        SavingsAccountInput input = new() { Basis = InterestBasis.DailyBalance, RateText = rate, BaseRateText = baseRate };
        if (limit is not null)
        {
            input.Limit = limit;
        }

        // Act
        bool isInvalid = input.IsInvalid;

        // Assert
        Assert.Equal(expected, isInvalid);
    }

    /*
     * Этот тест проверяет, что предел, введённый с ошибкой, не пропадает молча.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void IsLimitInvalid_WhenTextIsNotAmount()
    {
        // Arrange
        SavingsAccountInput input = new() { Basis = InterestBasis.DailyBalance, RateText = "15", Limit = null };

        // Act
        bool isInvalid = input.IsLimitInvalid;

        // Assert
        Assert.True(isInvalid);
    }

    /*
     * Этот тест проверяет, что без ставки предел на сервер не уходит: его поля скрыты.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void CreateRequest_OmitsLimit_WithoutRate()
    {
        // Arrange
        SavingsAccountInput input = new() { Basis = InterestBasis.DailyBalance, Limit = 1000m, BaseRateText = "7" };

        // Act
        SaveAccountRequest request = input.CreateRequest(0m, _today);

        // Assert
        Assert.Equal(new SaveSavingsAccountRequest(), request);
    }

    /*
     * Этот тест проверяет подпись счёта в списке: с ожидаемой выплатой, без неё и без ставки.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", 540, true, "8,75 % · 31 декабря придёт около 540 ₽")]
    [InlineData("en", 540, true, "8.75 % · about 540 ₽ due December 31")]
    [InlineData("ru", null, true, "8,75 %")]
    [InlineData("ru", null, false, "Проценты начисляются на минимальный остаток за месяц")]
    public void GetSavings_DescribesAccount(string culture, int? expectedInterest, bool hasRate, string expected)
    {
        // Arrange
        IStringLocalizer localizer = CreateLocalizer(culture);
        SavingsAccountDetails account = _account with { ExpectedInterest = expectedInterest, CurrentRate = hasRate ? 8.75m : null };

        // Act
        string text = BudgetLabels.GetSavings(localizer, JanusMask.Visible, account, _today);

        // Assert
        Assert.Equal(expected, text.Replace('\u00a0', ' '));
    }

    /*
     * Этот тест проверяет, что способ начисления можно выбрать только у нового счёта.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SavingsFields_OfferBasis_ForNewAccount(bool isExisting, bool expected)
    {
        // Arrange
        CreateLocalizer("ru");
        await using ComponentRenderer renderer = new();
        SavingsAccountInput input = isExisting ? new SavingsAccountInput(_account) : new SavingsAccountInput();

        // Act
        string html = await renderer.RenderAsync<SavingsFields>(new() { [nameof(SavingsFields.Input)] = input });

        // Assert
        Assert.Equal(expected, html.Contains("aria-pressed"));
    }

    /*
     * Этот тест проверяет, что на странице счёта указаны месяц ставки, ожидаемая выплата или отметка о том, что проценты уже выплачены.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(540, null, "за ноябрь")]
    [InlineData(540, null, "Ожидается за декабрь")]
    [InlineData(540, null, "≈ 540 ₽")]
    [InlineData(null, null, "Уже выплачено")]
    [InlineData(540, 15, "до 1 000 ₽, сверх — 7 %")]
    public async Task SavingsSummary_ShowsInterest(int? expectedInterest, int? rate, string expected)
    {
        // Arrange
        CreateLocalizer("ru");
        await using ComponentRenderer renderer = new();
        SavingsAccountDetails account = _account with { ExpectedInterest = expectedInterest };
        account = rate is null ? account : account with { Rate = rate, RateLimit = 1000m, BaseRate = 7m };

        // Act
        string html = await renderer.RenderAsync<SavingsSummary>(new() { [nameof(SavingsSummary.Account)] = account, [nameof(SavingsSummary.Today)] = _today });

        // Assert
        Assert.Contains(expected, WebUtility.HtmlDecode(html).Replace('\u00a0', ' '));
    }

    private static IStringLocalizer CreateLocalizer(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;

        return new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .BuildServiceProvider()
            .GetRequiredService<IStringLocalizer<BudgetMudTexts>>();
    }
}
