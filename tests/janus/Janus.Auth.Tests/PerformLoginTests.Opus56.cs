/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит интеграционные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс PerformLoginModel и показ его ошибок на странице Login.
 *
 * Тесты покрывают следующие аспекты:
 * 1. При недействительном токене адрес возврата передаётся странице входа.
 * 2. Чужой адрес возврата отбрасывается и при ошибке, и при успешном входе.
 * 3. Страница входа объясняет ошибку на языке пользователя.
 * 4. Неизвестный код ошибки не показывает сообщения.
 */

using System.Net;
using System.Text.RegularExpressions;

namespace Janus.Auth.Tests;

public partial class PerformLoginTests
{
    private const string ALERT = "role=\"alert\"";

    /*
     * Этот тест проверяет, что после недействительного токена страница входа получает код ошибки
     * и только свой адрес возврата.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("/connect/authorize?a=1&b=2", "/login?error=expired&returnUrl=%2Fconnect%2Fauthorize%3Fa%3D1%26b%3D2")]
    [InlineData(null, "/login?error=expired")]
    [InlineData("/", "/login?error=expired")]
    [InlineData("https://evil.test/", "/login?error=expired")]
    [InlineData("//evil.test", "/login?error=expired")]
    [InlineData("/\\evil.test", "/login?error=expired")]
    [InlineData("/account/perform-login?token=used", "/login?error=expired")]
    public async Task PerformLogin_RedirectsToLogin_WhenTokenIsExpired(string? returnUrl, string expectedLocation)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AuthServerFixture server = await AuthServerFixture.StartAsync(cancellationToken);
        string path = "/account/perform-login?token=expired"
            + (returnUrl is null ? string.Empty : $"&returnUrl={Uri.EscapeDataString(returnUrl)}");

        // Act
        using HttpResponseMessage response = await server.GetAsync(path, cancellationToken);

        // Assert
        Assert.Equal(expectedLocation, response.Headers.Location?.OriginalString);
    }

    /*
     * Этот тест проверяет, что успешный вход с чужим адресом возврата ведёт на главную страницу,
     * а не на чужой сайт и не к ошибке сервера.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("https://evil.test/")]
    [InlineData("//evil.test")]
    public async Task PerformLogin_RedirectsToRoot_WhenReturnUrlIsForeign(string returnUrl)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AuthServerFixture server = await AuthServerFixture.StartAsync(cancellationToken);

        // Act
        string location = await server.SignInAsync(returnUrl, cancellationToken);

        // Assert
        Assert.Equal("/", location);
    }

    /*
     * Этот тест проверяет, что страница входа показывает причину ошибки на языке пользователя.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("expired", "ru", "Вход не завершился вовремя. Введите данные ещё раз.")]
    [InlineData("expired", "en", "Your sign-in timed out. Please enter your details again.")]
    [InlineData("not_found", "ru", "Не удалось выполнить вход. Повторите попытку позже.")]
    [InlineData("unknown", "en", "Couldn't sign you in. Please try again later.")]
    public async Task Login_ShowsMessage_WhenErrorIsKnown(string error, string language, string expectedMessage)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AuthServerFixture server = await AuthServerFixture.StartAsync(cancellationToken);

        // Act
        string html = await GetHtmlAsync(server, $"/login?error={error}", language, cancellationToken);

        // Assert
        Assert.Matches($"(?s){ALERT}.*{Regex.Escape(expectedMessage)}", html);
    }

    /*
     * Этот тест проверяет, что без ошибки и с неизвестным кодом сообщения на странице нет.
     */
    [Theory(Timeout = TestTimeouts.DATABASE)]
    [InlineData("/login")]
    [InlineData("/login?error=")]
    [InlineData("/login?error=some-text")]
    public async Task Login_HidesMessage_WhenErrorIsNotKnown(string path)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        await using AuthServerFixture server = await AuthServerFixture.StartAsync(cancellationToken);

        // Act
        string html = await GetHtmlAsync(server, path, "ru", cancellationToken);

        // Assert
        Assert.DoesNotContain(ALERT, html);
    }

    private static async Task<string> GetHtmlAsync(
        AuthServerFixture server,
        string path,
        string language,
        CancellationToken cancellationToken)
    {
        HttpRequestMessage request = new(HttpMethod.Get, path);
        request.Headers.Add("Accept-Language", language);

        using HttpResponseMessage response = await server.SendAsync(request, cancellationToken);

        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(cancellationToken));
    }
}
