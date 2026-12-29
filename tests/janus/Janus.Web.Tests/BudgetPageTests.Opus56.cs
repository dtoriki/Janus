/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс BudgetPage.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Причина отказа, если API не ответил на изменение вовремя.
 */

using Janus.Web.Services;
using Janus.Web.Shared;

namespace Janus.Web.Tests;

public partial class BudgetPageTests
{
    /*
     * Этот тест проверяет, что окно получает причину отказа, если время ожидания ответа истекло.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ChangeAsync_ReturnsFailure_WhenRequestTimesOut()
    {
        // Arrange
        using PageServer server = new() { IsSilent = true };
        await using PageHost<EmptyPage> host = new(server, timeout: TimeSpan.FromMilliseconds(50));
        await host.OpenAsync();

        // Act
        string? failure = await host.InvokeAsync(() => host.Page.DeleteCategoryAsync());

        // Assert
        Assert.NotNull(failure);
    }

    private sealed class EmptyPage : BudgetPage
    {
        public Task<string?> DeleteCategoryAsync()
        {
            return ChangeAsync(() => Client.DeleteCategoryAsync(Guid.Empty));
        }

        protected override Task LoadAsync()
        {
            return Task.CompletedTask;
        }
    }
}
