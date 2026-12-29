/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс NewAccount.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Форма, если API не ответил на первый запрос вовремя.
 * 2. Причина отказа, если API не ответил на сохранение вовремя.
 */

using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Web.Pages;

namespace Janus.Web.Tests;

public partial class NewAccountTests
{
    /*
     * Этот тест проверяет, что форма выводится, даже если узнать о других счетах не удалось.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task OnInitializedAsync_ShowsForm_WhenRequestTimesOut()
    {
        // Arrange
        using PageServer server = new() { IsSilent = true };
        await using PageHost<NewAccount> host = new(server, timeout: TimeSpan.FromMilliseconds(50));

        // Act
        await host.OpenAsync();
        await host.Loading;

        // Assert
        Assert.True(host.IsShown<NewAccountForm>());
    }

    /*
     * Этот тест проверяет, что форма получает причину отказа, если время ожидания ответа истекло.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task SaveAsync_ReturnsFailure_WhenRequestTimesOut()
    {
        // Arrange
        using PageServer server = new();
        await using PageHost<NewAccount> host = new(server, timeout: TimeSpan.FromMilliseconds(500));
        await host.OpenAsync();
        await host.Loading;
        Func<SaveAccountRequest, Task<string?>> onSave = host.GetParameter<NewAccountForm, Func<SaveAccountRequest, Task<string?>>>(nameof(NewAccountForm.OnSave));
        server.IsSilent = true;

        // Act
        string? failure = await host.InvokeAsync(() => onSave(new SaveAccountRequest() { Name = "Счёт" }));

        // Assert
        Assert.NotNull(failure);
    }
}
