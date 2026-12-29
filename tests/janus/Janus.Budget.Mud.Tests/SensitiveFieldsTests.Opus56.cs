/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются класс SensitiveFields и вывод компонентов бюджета в режиме маски.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Каждое текстовое и целочисленное поле данных помечено: чувствительное оно или нет.
 * 2. Условие VisibleWith называет существующее свойство.
 * 3. Название операции видно с MCC и скрыто без него.
 * 4. Поле без отметки скрыто.
 * 5. Списки, итоги, поля операции, данные брокерского счёта, «Поток» и «Время» не выводят в разметку ни одного чувствительного значения.
 */

using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Mud;
using Janus.Mud.Components;
using Janus.Mud.Tests;
using Microsoft.AspNetCore.Components;
using Moq;

namespace Janus.Budget.Mud.Tests;

// Вызовы JavaScript здесь только описывают заглушку, поэтому обрабатывать их ошибки не нужно.
#pragma warning disable BL0016

public partial class SensitiveFieldsTests
{
    private sealed record Unmarked(string Text);

    // Имя, номер счёта и сумма, которых в разметке быть не должно.
    private const string PERSON = "Щукин";
    private const string DIGITS = "4826";
    private const string SHOP = "Пятёрочка";
    private const decimal AMOUNT = 777m;

    private static readonly DateOnly _today = new(2026, 12, 28);
    private static readonly Guid _account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    /*
     * Этот тест проверяет, что у каждого нового поля решено, скрывать ли его. Запросы к серверу на экран не выводятся,
     * а суммы скрыты всегда, поэтому их помечать не нужно.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Contracts_HaveMark_OnEveryField()
    {
        // Act
        string[] unmarked = GetFields()
            .Where(property => property.GetCustomAttribute<SensitiveAttribute>() is null == property.GetCustomAttribute<NotSensitiveAttribute>() is null)
            .Select(property => $"{property.DeclaringType!.Name}.{property.Name}")
            .ToArray();

        // Assert
        Assert.Empty(unmarked);
    }

    /*
     * Этот тест проверяет, что условие показа ссылается на свойство того же типа.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Contracts_HaveExistingProperty_InVisibleWith()
    {
        // Act
        string[] broken = GetFields()
            .Select(property => (Property: property, property.GetCustomAttribute<SensitiveAttribute>()?.VisibleWith))
            .Where(field => field.VisibleWith is not null && field.Property.DeclaringType!.GetProperty(field.VisibleWith) is null)
            .Select(field => field.VisibleWith!)
            .ToArray();

        // Assert
        Assert.Empty(broken);
    }

    /*
     * Этот тест проверяет, что название торговой точки видно, а название перевода скрыто.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("5411", SHOP, SHOP)]
    [InlineData(null, PERSON, JanusMask.MASK)]
    [InlineData(null, null, null)]
    public void Show_HidesTitle_WhenThereIsNoMcc(string? mcc, string? title, string? expected)
    {
        // Arrange
        OperationDetails operation = CreateOperation(OperationKind.Expense, 0, mcc, title);

        // Act
        string? text = JanusMask.Hidden.Show(operation, nameof(operation.Title));

        // Assert
        Assert.Equal(expected, text);
    }

    /*
     * Этот тест проверяет, что при открытых значениях чувствительное поле выводится как есть.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Show_ReturnsValue_WhenVisible()
    {
        // Arrange
        OperationDetails operation = CreateOperation(OperationKind.Expense, 0, null, PERSON);

        // Act
        string? text = JanusMask.Visible.Show(operation, nameof(operation.Title));

        // Assert
        Assert.Equal(PERSON, text);
    }

    /*
     * Этот тест проверяет, что поле без отметки считается чувствительным.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void Show_HidesField_WithoutMark()
    {
        // Act
        string? text = JanusMask.Hidden.Show(new Unmarked(PERSON), nameof(Unmarked.Text));

        // Assert
        Assert.Equal(JanusMask.MASK, text);
    }

    /*
     * Этот тест проверяет, что в режиме маски компонент не выводит в разметку имя, номер счёта и сумму.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(nameof(AccountList))]
    [InlineData(nameof(AccountSummary))]
    [InlineData(nameof(AccountTotalList))]
    [InlineData(nameof(CreditSummary))]
    [InlineData(nameof(MoneyField))]
    [InlineData(nameof(MoneyFlow))]
    [InlineData(nameof(MoneyTimeline))]
    [InlineData(nameof(OperationList))]
    [InlineData(nameof(BrokerageSummary))]
    [InlineData(nameof(SavingsFields))]
    [InlineData(nameof(SavingsSummary))]
    [InlineData(nameof(HoldingList))]
    [InlineData(nameof(OperationForm))]
    [InlineData(nameof(TradeList))]
    [InlineData(nameof(ValueChart))]
    public async Task Component_RendersNoSensitiveValue_WhenHidden(string component)
    {
        // Act
        string html = await RenderAsync(component, "hidden");

        // Assert
        Assert.DoesNotMatch($"{PERSON}|{DIGITS}|777", html);
    }

    /*
     * Этот тест проверяет, что данные прошлого теста действительно попадают в разметку, когда маска выключена.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData(nameof(AccountList))]
    [InlineData(nameof(AccountSummary))]
    [InlineData(nameof(AccountTotalList))]
    [InlineData(nameof(CreditSummary))]
    [InlineData(nameof(MoneyField))]
    [InlineData(nameof(MoneyFlow))]
    [InlineData(nameof(MoneyTimeline))]
    [InlineData(nameof(OperationList))]
    [InlineData(nameof(BrokerageSummary))]
    [InlineData(nameof(SavingsFields))]
    [InlineData(nameof(SavingsSummary))]
    [InlineData(nameof(HoldingList))]
    [InlineData(nameof(OperationForm))]
    [InlineData(nameof(TradeList))]
    [InlineData(nameof(ValueChart))]
    public async Task Component_RendersSensitiveValue_WhenVisible(string component)
    {
        // Act
        string html = await RenderAsync(component, "visible");

        // Assert
        Assert.Matches($"{PERSON}|{DIGITS}|777", html);
    }

    private static IEnumerable<PropertyInfo> GetFields()
    {
        return typeof(OperationDetails).Assembly.GetExportedTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && !type.Name.EndsWith("Request") && !type.IsSubclassOf(typeof(Attribute)))
            .SelectMany(type => type.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(property => property.PropertyType == typeof(string) || (Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType) is { } type && (type == typeof(int) || type == typeof(long)));
    }

    private static async Task<string> RenderAsync(string component, string saved)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru");
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
        await using ComponentRenderer renderer = new();
        renderer.JsRuntime
            .Setup(runtime => runtime.InvokeAsync<string?>("localStorage.getItem", It.IsAny<object?[]>()))
            .ReturnsAsync(saved);
        (Type type, Dictionary<string, object?> parameters) = GetComponent(component);
        RenderFragment content = builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddMultipleAttributes(1, parameters!);
            builder.CloseComponent();
        };

        string html = await renderer.RenderAsync<JanusMaskProvider>(new() { [nameof(JanusMaskProvider.ChildContent)] = content });

        // Случайные идентификаторы полей могут содержать искомые цифры.
        return Regex.Replace(html, " (id|for|aria-[a-z]+by)=\"[^\"]*\"", string.Empty);
    }

    private static (Type Type, Dictionary<string, object?> Parameters) GetComponent(string name)
    {
        CreditAccountDetails credit = new(_account, "Кредитка", AMOUNT, -AMOUNT, Bank.AlfaBank, DIGITS) { Limit = 1777m };
        AccountDetails[] accounts = [credit, new AccountDetails(Guid.NewGuid(), "Карта", 0m, AMOUNT, Bank.AlfaBank, DIGITS)];
        OperationDetails[] operations =
        [
            CreateOperation(OperationKind.Expense, -4, null, PERSON),
            CreateOperation(OperationKind.Income, 4, null, PERSON),
            CreateOperation(OperationKind.Expense, -5, null, PERSON) with { ExternalAccountNumber = "4081781000000000" + DIGITS },
        ];
        TitleTotal[] titles = [new TitleTotal(PERSON, AMOUNT)];
        CategoryTotal[] categories = [new CategoryTotal("Другое", AMOUNT)];
        MccTotal[] mccs = [new MccTotal(null, AMOUNT)];
        AccountReport report = new(AMOUNT, AMOUNT, categories, categories, mccs, mccs, titles, titles, AMOUNT, AMOUNT, _today);
        FlowReport flow = new(categories, categories, mccs, mccs, titles, titles, [], AMOUNT, _today);
        DailyBalance[] balances = Enumerable.Range(-MoneyTimeline.DAYS_PER_SIDE, (MoneyTimeline.DAYS_PER_SIDE * 2) + 1)
            .Select(day => new DailyBalance(_today.AddDays(day), AMOUNT))
            .ToArray();

        SecurityDetails security = new(Guid.NewGuid(), "CODE", "Бумага", SecurityKind.Share, 1m);
        BrokerageAccountDetails brokerage = new(_account, "Брокерский", 0m, AMOUNT) { SecuritiesValue = AMOUNT, SecuritiesCost = 1777m, Deposited = AMOUNT, UnknownTrades = AMOUNT };
        SavingsAccountDetails savings = new(_account, "Копилка", 0m, AMOUNT)
        {
            Rate = 15m,
            RateLimit = AMOUNT,
            BaseRate = 7m,
            CurrentRate = 15m,
            LastPayment = new InterestPayment(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), AMOUNT, 15m),
            InterestTotal = AMOUNT,
            ExpectedInterest = AMOUNT,
        };
        TradeDetails trade = new(Guid.NewGuid(), TradeKind.Sell, _today, security, 777, AMOUNT, AMOUNT, true, AMOUNT);
        AccountValue[] values = [new AccountValue(_today.AddDays(-1), AMOUNT, 0m), new AccountValue(_today, 1777m, 0m)];
        OperationFormOptions form = new()
        {
            Accounts = accounts,
            Categories = [],
            Operation = operations[^1],
            Today = _today,
            OnSave = _ => Task.FromResult<string?>(null),
        };

        return name switch
        {
            nameof(AccountList) => (typeof(AccountList), new() { ["Accounts"] = accounts, ["Today"] = _today }),
            nameof(AccountSummary) => (typeof(AccountSummary), new() { ["Report"] = report, ["Period"] = BudgetPeriod.CurrentMonth, ["Today"] = _today }),
            nameof(AccountTotalList) => (typeof(AccountTotalList), new() { ["Report"] = report, ["Grouping"] = FlowGrouping.Title }),
            nameof(CreditSummary) => (typeof(CreditSummary), new() { ["Account"] = credit, ["Today"] = _today }),
            nameof(MoneyField) => (typeof(MoneyField), new() { ["Value"] = AMOUNT }),
            nameof(MoneyFlow) => (typeof(MoneyFlow), new() { ["Report"] = flow, ["CreditDebt"] = AMOUNT, ["Period"] = BudgetPeriod.CurrentMonth, ["Grouping"] = FlowGrouping.Title, ["Today"] = _today }),
            nameof(MoneyTimeline) => (typeof(MoneyTimeline), new() { ["Balances"] = balances, ["Operations"] = operations, ["Accounts"] = accounts, ["Today"] = _today }),
            nameof(OperationList) => (typeof(OperationList), new() { ["Operations"] = operations, ["Accounts"] = accounts, ["Today"] = _today }),
            nameof(BrokerageSummary) => (typeof(BrokerageSummary), new() { ["Account"] = brokerage, ["Today"] = _today }),
            nameof(SavingsFields) => (typeof(SavingsFields), new() { ["Input"] = new SavingsAccountInput(savings) }),
            nameof(SavingsSummary) => (typeof(SavingsSummary), new() { ["Account"] = savings, ["Today"] = _today }),
            nameof(HoldingList) => (typeof(HoldingList), new() { ["Holdings"] = new[] { new HoldingDetails(security, 777, AMOUNT) } }),
            nameof(OperationForm) => (typeof(OperationForm), new() { ["FormId"] = "form", ["Options"] = form }),
            nameof(TradeList) => (typeof(TradeList), new() { ["Trades"] = new[] { trade }, ["Today"] = _today }),
            nameof(ValueChart) => (typeof(ValueChart), new() { ["Values"] = values, ["Today"] = _today }),
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
    }

    private static OperationDetails CreateOperation(OperationKind kind, int day, string? mcc, string? title)
    {
        return new OperationDetails(Guid.NewGuid(), kind, _today.AddDays(day), AMOUNT, _account, null, null, mcc, title);
    }
}
