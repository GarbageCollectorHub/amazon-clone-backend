using AMZN.Data.Entities;

namespace AMZN.Repositories.Users
{
    public interface IUserRefreshTokenRepository
    {
        Task AddRefreshTokenAsync(UserRefreshToken token);
        Task<UserRefreshToken?> GetValidByHashAsync(string tokenHash);

        /// <summary>
        /// Отзывает токен, только если он ещё действует. Если два запроса одновременно
        /// обновляют сессию с одним токеном, только один получит <see langword="true"/>.
        /// </summary>
        Task<bool> TryRevokeAsync(string tokenHash);

        /// <summary>
        /// Отзывает refresh-токены пользователя на всех устройствах, включая текущее.
        /// Уже выданные access-токены продолжают действовать.
        /// </summary>
        Task RevokeAllAsync(Guid userId, CancellationToken ct);
    }
}
