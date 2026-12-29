/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс Home.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Уход со страницы, пока сохраняется изменение.
 * 2. Уход со страницы, пока читается выбранный вид.
 */

using Janus.Web.Pages;

namespace Janus.Web.Tests;

public partial class HomeTests
{
    /*
     * Этот тест проверяет, что изменение, сохранённое после ухода со страницы, завершается без ошибки.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ChangeAsync_Succeeds_WhenPageIsLeft()
    {
        // Arrange
        using PageServer server = new();
        await using PageHost<HomeProbe> host = new(server);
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
     * Этот тест проверяет, что покинутая страница не загружает данные после сохранения.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ChangeAsync_SendsNoRequests_WhenPageIsLeft()
    {
        // Arrange
        using PageServer server = new();
        await using PageHost<HomeProbe> host = new(server);
        await host.OpenAsync();
        await host.Loading;
        TaskCompletionSource<string?> saving = new();
        Task<string?> change = host.InvokeAsync(() => host.Page.SaveAsync(saving.Task));
        await host.LeaveAsync();
        int expected = server.RequestCount;

        // Act
        saving.SetResult(null);
        await Record.ExceptionAsync(() => change);

        // Assert
        Assert.Equal(expected, server.RequestCount);
    }

    /*
     * Этот тест проверяет, что уход со страницы до чтения выбранного вида не приводит к ошибке.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task OnInitializedAsync_Succeeds_WhenPageIsLeft()
    {
        // Arrange
        PageStorage storage = new();
        storage.Hold();
        using PageServer server = new();
        await using PageHost<HomeProbe> host = new(server, storage);
        await host.OpenAsync();
        await host.LeaveAsync();

        // Act
        Exception? exception = await Record.ExceptionAsync(() =>
        {
            storage.Release();

            return host.Loading;
        });

        // Assert
        Assert.Null(exception);
    }

    private sealed class HomeProbe : Home
    {
        public Task<string?> SaveAsync(Task<string?> saving)
        {
            return ChangeAsync(() => saving);
        }
    }
}
