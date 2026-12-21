using AMZN.Data.Entities;
using AMZN.Shared.Limits;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace AMZN.Security.Tokens
{
    public class JwtService : IJwtService
    {
        private readonly IConfiguration _config;

        public JwtService(IConfiguration config)
        {
            _config = config;
        }

        public (string token, int expiresInSeconds) GenerateAccessToken(User user)
        {
            var now = DateTime.UtcNow;
            var minutes = int.TryParse(_config[JwtConfiguration.ExpiresMinutesKey], out var m) ? m : JwtLimits.AccessTokenDefaultMinutes;
            return CreateAccessToken(user.Id, user.Email, user.Role.ToString(), user.FirstName, user.LastName, now, now.AddMinutes(minutes));
        }

        public (string token, int expiresInSeconds)? UpdateNameClaims(ClaimsPrincipal principal, string firstName, string lastName)
        {
            if (principal.FindFirstValue(ClaimTypes.GivenName) == firstName &&
                principal.FindFirstValue(ClaimTypes.Surname) == lastName)
                return null;

            // Правка профиля не заменяет refresh. Сохраняем права и срок из проверенного JWT,
            // даже если в БД с момента входа уже поменялась роль пользователя.
            if (principal.Identity?.IsAuthenticated != true ||
                !Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
                principal.FindFirstValue(ClaimTypes.Email) is not string email ||
                principal.FindFirstValue(ClaimTypes.Role) is not string role ||
                !long.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Exp), out var exp))
                return null;

            var now = DateTime.UtcNow;
            var expires = DateTimeOffset.FromUnixTimeSeconds(exp).UtcDateTime;
            // Токен мог истечь во время сохранения или попасть в допуск ClockSkew.
            if ((expires - now).TotalSeconds < 1)
                return null;

            return CreateAccessToken(id, email, role, firstName, lastName, now, expires);
        }

        private (string token, int expiresInSeconds) CreateAccessToken(Guid id, string email, string role,
            string? firstName, string? lastName, DateTime now, DateTime expires)
        {
            var keyBytes = JwtConfiguration.ReadSigningKey(_config);
            var creds = new SigningCredentials(new SymmetricSecurityKey(keyBytes), SecurityAlgorithms.HmacSha256);
            var claims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Role, role),
                new Claim(ClaimTypes.Email, email),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            if (!string.IsNullOrWhiteSpace(firstName))
                claims.Add(new Claim(ClaimTypes.GivenName, firstName));
            if (!string.IsNullOrWhiteSpace(lastName))
                claims.Add(new Claim(ClaimTypes.Surname, lastName));

            var token = new JwtSecurityToken(
                issuer: _config[JwtConfiguration.IssuerKey],      // iss
                audience: _config[JwtConfiguration.AudienceKey],  // aud
                claims: claims,                     // payload
                notBefore: now,                     // nbf: токен валиден не раньше этого времени (ставим now — валиден сразу)
                expires: expires,                   // exp: срок жизни токена
                signingCredentials: creds           // подпись токена (HS256 + secret key)
            );

            var jwt = new JwtSecurityTokenHandler().WriteToken(token);
            return (jwt, (int)(expires - now).TotalSeconds);
        }

        public string GenerateRefreshToken()
        {
            // refresh token - случайная base64Url строка для обновления access токена
            return GenerateBase64UrlToken(JwtLimits.RefreshTokenEntropyBytes);
        }

        public string HashRefreshToken(string refreshToken)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)); 
            return Convert.ToHexString(bytes);
        }

        private static string GenerateBase64UrlToken(int bytesLength)
        {
            // base64Url (без + / =)
            var bytes = RandomNumberGenerator.GetBytes(bytesLength);

            return Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');
        }

    }

}

