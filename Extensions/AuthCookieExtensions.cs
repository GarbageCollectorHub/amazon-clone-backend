using AMZN.Security.Tokens;
using AMZN.DTOs.Auth;

namespace AMZN.Extensions;

internal static class AuthCookieExtensions
{
    public static void SetAuthCookies(this HttpResponse response, AuthResponseDto tokens)
    {
        response.SetAccessTokenCookie(tokens.AccessToken, tokens.ExpiresInSeconds);
        response.Cookies.Append(JwtConfiguration.RefreshTokenCookieName, tokens.RefreshToken,
            CreateCookieOptions(response, tokens.RefreshExpiresInSeconds));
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
