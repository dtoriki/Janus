/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс SharedAccessTokenProvider.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Одновременные запросы токена с одними и с разными параметрами.
 * 2. Новый запрос после завершения предыдущего.
 * 3. Повтор после отказа в обновлении.
 */

using Janus.Web.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Moq;

namespace Janus.Web.Tests;

public partial class SharedAccessTokenProviderTests
{
    /*
     * Этот тест проверяет, что одновременные запросы с одними параметрами обновляют токен один раз:
     * сервер авторизации принимает один refresh-токен только от одного из одновременных запросов.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task RequestAccessToken_AsksOnce_WhenRequestsAreSimultaneous()
    {
        // Arrange
        AccessTokenRequestOptions options = new();
        TaskCompletionSource<AccessTokenResult> refresh = new();
        Mock<IAccessTokenProvider> inner = new();
        inner.Setup(provider => provider.RequestAccessToken(options)).Returns(() => new ValueTask<AccessTokenResult>(refresh.Task));
        SharedAccessTokenProvider provider = new(inner.Object);

        // Act
        Task<AccessTokenResult> first = provider.RequestAccessToken(options).AsTask();
        Task<AccessTokenResult> second = provider.RequestAccessToken(options).AsTask();
        refresh.SetResult(CreateResult(AccessTokenResultStatus.Success));
        await Task.WhenAll(first, second);

        // Assert
        inner.Verify(provider => provider.RequestAccessToken(options), Times.Once);
    }

    /*
     * Этот тест проверяет, что запрос с другими параметрами не получает чужой ответ.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task RequestAccessToken_AsksSeparately_WhenOptionsDiffer()
    {
        // Arrange
        AccessTokenRequestOptions options = new();
        AccessTokenRequestOptions otherOptions = new() { Scopes = ["other"] };
        AccessTokenResult expected = CreateResult(AccessTokenResultStatus.Success);
        Mock<IAccessTokenProvider> inner = new();
        inner.Setup(provider => provider.RequestAccessToken(options)).Returns(new ValueTask<AccessTokenResult>(new TaskCompletionSource<AccessTokenResult>().Task));
        inner.Setup(provider => provider.RequestAccessToken(otherOptions)).ReturnsAsync(expected);
        SharedAccessTokenProvider provider = new(inner.Object);
        _ = provider.RequestAccessToken(options).AsTask();

        // Act
        AccessTokenResult result = await provider.RequestAccessToken(otherOptions);

        // Assert
        Assert.Same(expected, result);
    }

    /*
     * Этот тест проверяет, что завершённый запрос не запоминается: срок токена мог истечь.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task RequestAccessToken_AsksAgain_WhenPreviousRequestIsCompleted()
    {
        // Arrange
        AccessTokenRequestOptions options = new();
        Mock<IAccessTokenProvider> inner = new();
        inner.Setup(provider => provider.RequestAccessToken(options)).ReturnsAsync(CreateResult(AccessTokenResultStatus.Success));
        SharedAccessTokenProvider provider = new(inner.Object);

        // Act
        await provider.RequestAccessToken(options);
        await provider.RequestAccessToken(options);

        // Assert
        inner.Verify(provider => provider.RequestAccessToken(options), Times.Exactly(2));
    }

    /*
     * Этот тест проверяет, что после отказа токен запрашивается ещё раз:
     * refresh-токен мог одновременно использовать таймер обновления или другая вкладка.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task RequestAccessToken_ReturnsToken_WhenRepeatSucceeds()
    {
        // Arrange
        AccessTokenRequestOptions options = new();
        Mock<IAccessTokenProvider> inner = new();
        inner.SetupSequence(provider => provider.RequestAccessToken(options))
            .ReturnsAsync(CreateResult(AccessTokenResultStatus.RequiresRedirect))
            .ReturnsAsync(CreateResult(AccessTokenResultStatus.Success));
        SharedAccessTokenProvider provider = new(inner.Object);

        // Act
        AccessTokenResult result = await provider.RequestAccessToken(options);

        // Assert
        Assert.Equal(AccessTokenResultStatus.Success, result.Status);
    }

    /*
     * Этот тест проверяет, что повтор только один: завершённый вход повторами не восстановить.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task RequestAccessToken_AsksTwice_WhenSessionIsOver()
    {
        // Arrange
        AccessTokenRequestOptions options = new();
        Mock<IAccessTokenProvider> inner = new();
        inner.Setup(provider => provider.RequestAccessToken(options)).ReturnsAsync(CreateResult(AccessTokenResultStatus.RequiresRedirect));
        SharedAccessTokenProvider provider = new(inner.Object);

        // Act
        await provider.RequestAccessToken(options);

        // Assert
        inner.Verify(provider => provider.RequestAccessToken(options), Times.Exactly(2));
    }

    private static AccessTokenResult CreateResult(AccessTokenResultStatus status)
    {
        return new AccessTokenResult(status, new AccessToken(), null, null);
    }
}
