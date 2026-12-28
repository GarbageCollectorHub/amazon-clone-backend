using AMZN.DTOs.Auth;

namespace AMZN.Services.Auth
{
    public interface IAuthService
    {
        Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto);
        Task<AuthResponseDto> LoginAsync(LoginRequestDto dto);

        /// <summary>
        /// Выдаёт токены без пароля только для демоаккаунта. Если его удалить,
        /// регистрация с тем же email не даст доступ через кнопку демовхода.
        /// </summary>
        Task<AuthResponseDto> DemoLoginAsync();

        /// <summary>
        /// Выдаёт новую пару токенов и отзывает использованный refresh-токен.
        /// Повторно обновить сессию с тем же токеном нельзя.
        /// </summary>
        Task<AuthResponseDto> RefreshAsync(RefreshRequestDto dto);
        Task RevokeRefreshTokenAsync(string? refreshToken);
    }
}
