using AMZN.Data.Entities;
using System.Security.Claims;

namespace AMZN.Security.Tokens
{
    public interface IJwtService
    {
        (string token, int expiresInSeconds) GenerateAccessToken(User user);
        (string token, int expiresInSeconds)? UpdateNameClaims(ClaimsPrincipal principal, string firstName, string lastName);
        string GenerateRefreshToken();
        string HashRefreshToken(string refreshToken);

    }
}
