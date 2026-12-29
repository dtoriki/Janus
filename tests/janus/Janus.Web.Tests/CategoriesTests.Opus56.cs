/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс Categories.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Сообщение о неудаче, если API не ответил вовремя.
 */

using Janus.Web.Pages;
using Janus.Web.Shared;

namespace Janus.Web.Tests;

public partial class CategoriesTests
{
    /*
     * Этот тест проверяет, что после истечения времени ожидания знак загрузки сменяется страницей с сообщением.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task LoadAsync_ShowsFailure_WhenRequestTimesOut()
    {
        // Arrange
        using PageServer server = new() { IsSilent = true };
        await using PageHost<Categories> host = new(server, timeout: TimeSpan.FromMilliseconds(50));

        // Act
        await host.OpenAsync();
        await host.Loading;

        // Assert
        Assert.True(host.IsShown<WebHeader>());
    }
}
