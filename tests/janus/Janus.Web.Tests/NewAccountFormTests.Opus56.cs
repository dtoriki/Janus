/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс NewAccountForm.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Название подставлено по виду счёта на языке страницы.
 * 2. При смене вида меняется только подставленное или пустое название.
 */

using System.Globalization;
using Janus.Budget.Mud;
using Janus.Budget.Mud.Components;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace Janus.Web.Tests;

public partial class NewAccountFormTests
{
    /*
     * Этот тест проверяет, какое название подставлено каждому виду.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("ru", typeof(OrdinaryAccountInput), "Карта")]
    [InlineData("ru", typeof(CreditAccountInput), "Кредитная карта")]
    [InlineData("ru", typeof(BrokerageAccountInput), "Брокерский счёт")]
    [InlineData("ru", typeof(SavingsAccountInput), "Накопительный счёт")]
    [InlineData("en", typeof(SavingsAccountInput), "Savings account")]
    public async Task Name_FollowsKind(string language, Type kind, string expected)
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
        using PageServer server = new();
        await using PageHost<NewAccountForm> host = new(server);
        await host.OpenAsync();

        // Act
        await SelectKindAsync(host, kind);

        // Assert
        Assert.Equal(expected, GetName(host));
    }

    /*
     * Этот тест проверяет, что введённое название при смене вида остаётся, а пустое заменяется подсказкой нового вида.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("На отпуск", "На отпуск")]
    [InlineData("Карта", "Карта")]
    [InlineData("", "Кредитная карта")]
    [InlineData(" ", "Кредитная карта")]
    public async Task Name_IsKept_WhenEntered(string entered, string expected)
    {
        // Arrange
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("ru");
        using PageServer server = new();
        await using PageHost<NewAccountForm> host = new(server);
        await host.OpenAsync();
        EventCallback<string?> onNameChanged = host.GetParameter<MudTextField<string>, EventCallback<string?>>(nameof(MudTextField<string>.ValueChanged));
        await host.InvokeAsync(() => onNameChanged.InvokeAsync(entered));

        // Act
        await SelectKindAsync(host, typeof(CreditAccountInput));

        // Assert
        Assert.Equal(expected, GetName(host));
    }

    private static Task SelectKindAsync(PageHost<NewAccountForm> host, Type type)
    {
        AccountKindInput kind = host
            .GetParameter<AccountKindSwitch, IReadOnlyList<AccountKindInput>>(nameof(AccountKindSwitch.Kinds))
            .Single(kind => kind.GetType() == type);
        EventCallback<AccountKindInput> onKindChanged = host.GetParameter<AccountKindSwitch, EventCallback<AccountKindInput>>(nameof(AccountKindSwitch.ValueChanged));

        return host.InvokeAsync(() => onKindChanged.InvokeAsync(kind));
    }

    private static string? GetName(PageHost<NewAccountForm> host)
    {
        return host.GetParameter<MudTextField<string>, string?>(nameof(MudTextField<string>.Value));
    }
}
