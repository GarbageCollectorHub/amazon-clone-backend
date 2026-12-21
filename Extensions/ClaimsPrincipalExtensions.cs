using AMZN.ErrorHandling;
using System.Security.Claims;

namespace AMZN.Extensions
{
    public static class ClaimsPrincipalExtensions
    {
        public static Guid GetRequiredUserId(this ClaimsPrincipal user)
        {
            return user.GetUserIdOrNull() ?? throw InvalidClaims();
        }

        public static string GetRequiredClaim(this ClaimsPrincipal user, string claimType)
        {
            string? value = user.FindFirstValue(claimType);
            return string.IsNullOrWhiteSpace(value) ? throw InvalidClaims() : value;
        }

        // MVC сам выбирает ответ при отсутствии ID. API возвращает стандартную ошибку 401.
        public static Guid? GetUserIdOrNull(this ClaimsPrincipal user)
        {
            return Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out Guid userId)
                ? userId
                : null;
        }

        private static ApiException InvalidClaims() =>
            new(ErrorCodes.AuthClaimsInvalid, "Invalid auth claims", StatusCodes.Status401Unauthorized);
    }
}
