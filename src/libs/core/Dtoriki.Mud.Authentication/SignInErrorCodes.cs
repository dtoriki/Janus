namespace Dtoriki.Mud.Authentication;

/*
 * Коды ошибок, с которыми страница обмена токена возвращает браузер на страницу входа.
 * Форма входа показывает по ним сообщение на языке пользователя.
 */
internal static class SignInErrorCodes
{
    public const string EXPIRED = "expired";
    public const string NOT_FOUND = "not_found";
    public const string UNKNOWN = "unknown";
}
