using Microsoft.AspNetCore.Components.WebAssembly.Authentication;

namespace Janus.Web.Services;

/*
 * Объединяет одновременные запросы токена. Страница обращается к API несколькими запросами сразу, и с истёкшим
 * токеном каждый из них обновлял бы его сам, одним и тем же refresh-токеном. Сервер авторизации принимает такой
 * токен от одного из одновременных запросов, а отказ остальным отправляет пользователя на повторный вход.
 */
internal sealed class SharedAccessTokenProvider : IAccessTokenProvider
{
    private readonly IAccessTokenProvider _provider;

    private AccessTokenRequestOptions? _pendingOptions;
    private Task<AccessTokenResult>? _pending;

    public SharedAccessTokenProvider(IAccessTokenProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        _provider = provider;
    }

    public ValueTask<AccessTokenResult> RequestAccessToken()
    {
        return new ValueTask<AccessTokenResult>(RequestSharedAsync(null));
    }

    public ValueTask<AccessTokenResult> RequestAccessToken(AccessTokenRequestOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return new ValueTask<AccessTokenResult>(RequestSharedAsync(options));
    }

    // Обработчик запросов к API передаёт один и тот же экземпляр параметров, поэтому достаточно сравнить ссылки.
    private Task<AccessTokenResult> RequestSharedAsync(AccessTokenRequestOptions? options)
    {
        if (_pending is { IsCompleted: false } && ReferenceEquals(_pendingOptions, options))
        {
            return _pending;
        }

        _pendingOptions = options;
        _pending = RequestWithRepeatAsync(options);

        return _pending;
    }

    /*
     * Таймер обновления и копия вкладки используют refresh-токен в обход этого класса. Если они успели раньше,
     * повтор получит уже обновлённый токен либо обновит его сам: недавно использованный refresh-токен сервер принимает.
     */
    private async Task<AccessTokenResult> RequestWithRepeatAsync(AccessTokenRequestOptions? options)
    {
        AccessTokenResult result = await RequestAsync(options);

        return result.Status == AccessTokenResultStatus.RequiresRedirect ? await RequestAsync(options) : result;
    }

    private ValueTask<AccessTokenResult> RequestAsync(AccessTokenRequestOptions? options)
    {
        return options is null ? _provider.RequestAccessToken() : _provider.RequestAccessToken(options);
    }
}
