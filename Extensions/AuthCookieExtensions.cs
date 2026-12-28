using AMZN.Security.Tokens;
using AMZN.DTOs.Auth;
using AMZN.DTOs.Account;

namespace AMZN.Extensions;

internal static class AuthCookieExtensions
{
    public static void SetAuthCookies(this HttpResponse response, AuthResponseDto tokens)
    {
        response.SetAccessTokenCookie(tokens.AccessToken, tokens.ExpiresInSeconds);
        response.Cookies.Append(JwtConfiguration.RefreshTokenCookieName, tokens.RefreshToken,
            CreateCookieOptions(response, tokens.RefreshExpiresInSeconds));
    }

    /// <summary>
    /// Обновляет имя и фамилию в access-токене для меню профиля, не продлевая сессию.
    /// Если в запросе есть заголовок Authorization, cookie браузера не меняет.
    /// </summary>
    public static void UpdateProfileCookie(this HttpResponse response, IJwtService jwt, ProfileResponseDto profile)
    {
        var context = response.HttpContext;
        if (!string.IsNullOrWhiteSpace(context.Request.Headers.Authorization))
            return;

        var access = jwt.UpdateNameClaims(context.User, profile.FirstName, profile.LastName);
        if (access.HasValue)
            response.SetAccessTokenCookie(access.Value.token, access.Value.expiresInSeconds);
    }

    /// <summary>
    /// Удаляет обе cookie входа только для запросов без заголовка Authorization.
    /// При авторизации по Bearer-токену в браузере может быть открыт другой аккаунт.
    /// </summary>
    public static void DeleteSessionCookies(this HttpResponse response)
    {
        if (string.IsNullOrWhiteSpace(response.HttpContext.Request.Headers.Authorization))
            response.DeleteAuthCookies();
    }

    public static void SetAccessTokenCookie(this HttpResponse response, string token, int expiresInSeconds)
    {
        response.Cookies.Append(JwtConfiguration.AccessTokenCookieName, token,
            CreateCookieOptions(response, expiresInSeconds));
    }

    private static CookieOptions CreateCookieOptions(HttpResponse response, int expiresInSeconds) => new()
    {
        HttpOnly = true,
        Secure = response.HttpContext.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        IsEssential = true,
        Path = "/",
        MaxAge = TimeSpan.FromSeconds(expiresInSeconds)
    };

    public static void DeleteAuthCookies(this HttpResponse response)
    {
        var options = new CookieOptions
        {
            Secure = response.HttpContext.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        };

        response.Cookies.Delete(JwtConfiguration.AccessTokenCookieName, options);
        response.Cookies.Delete(JwtConfiguration.RefreshTokenCookieName, options);
    }
}
