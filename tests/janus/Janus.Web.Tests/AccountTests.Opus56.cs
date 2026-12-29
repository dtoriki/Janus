/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс Account.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Уход со страницы, пока сохраняется изменение.
 * 2. Уход со страницы, пока идёт первая загрузка.
 * 3. Уход со страницы, пока записывается выбранный график.
 */

using Janus.Budget.Contracts;
using Janus.Budget.Mud;
using Janus.Budget.Mud.Components;
using Janus.Web.Pages;
using Microsoft.AspNetCore.Components;

namespace Janus.Web.Tests;

public partial class AccountTests
{
    /*
     * Этот тест проверяет, что изменение, сохранённое после ухода со страницы, завершается без ошибки.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ChangeAsync_Succeeds_WhenPageIsLeft()
    {
        // Arrange
        using PageServer server = CreateServer();
        await using PageHost<AccountProbe> host = new(server);
        await host.OpenAsync();
        await host.Loading;
        TaskCompletionSource<string?> saving = new();
        Task<string?> change = host.InvokeAsync(() => host.Page.SaveAsync(saving.Task));
        await host.LeaveAsync();

        // Act
        Exception? exception = await Record.ExceptionAsync(() =>
        {
            saving.SetResult(null);

            return change;
        });

        // Assert
        Assert.Null(exception);
    }

    /*
     * Этот тест проверяет, что уход со страницы во время первой загрузки не приводит к ошибке.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task OnInitializedAsync_Succeeds_WhenPageIsLeft()
    {
        // Arrange
        using PageServer server = new() { IsSilent = true };
        await using PageHost<AccountProbe> host = new(server);
        await host.OpenAsync();

        // Act
        Exception? exception = await Record.ExceptionAsync(async () =>
        {
            await host.LeaveAsync();
            await host.Loading;
        });

        // Assert
        Assert.Null(exception);
    }

    /*
     * Этот тест проверяет, что уход со страницы сразу после выбора графика не приводит к ошибке.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task SelectViewAsync_Succeeds_WhenPageIsLeft()
    {
        // Arrange
        PageStorage storage = new();
        using PageServer server = CreateServer();
        await using PageHost<AccountProbe> host = new(server, storage);
        await host.OpenAsync();
        await host.Loading;
        EventCallback<BrokerageView> onSelect = host.GetParameter<BrokerageViewSwitch, EventCallback<BrokerageView>>(nameof(BrokerageViewSwitch.ValueChanged));
        storage.Hold();
        Task selection = host.InvokeAsync(() => onSelect.InvokeAsync(BrokerageView.Candles));
        await host.LeaveAsync();

        // Act
        Exception? exception = await Record.ExceptionAsync(() =>
        {
            storage.Release();

            return selection;
        });

        // Assert
        Assert.Null(exception);
    }

    // Идентификатор в адресе страницы не задан, поэтому у счёта он пустой.
    private static PageServer CreateServer()
    {
        AccountDetails[] accounts = [new BrokerageAccountDetails(Guid.Empty, "Брокерский", 0m, 0m)];

        return new PageServer()
            .Answer("/api/accounts", accounts)
            .Answer($"/api/accounts/{Guid.Empty}/report", new AccountReport(0m, 0m, [], [], [], [], [], [], 0m, 0m, null));
    }

    private sealed class AccountProbe : Account
    {
        public Task<string?> SaveAsync(Task<string?> saving)
        {
            return ChangeAsync(() => saving);
        }
    }
}
