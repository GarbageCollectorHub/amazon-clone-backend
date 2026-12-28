using AMZN.Data.Entities;

namespace AMZN.Repositories.Users
{
    public interface IUserRepository
    {
        Task AddUserAsync(User user);
        Task<bool> IsEmailTakenAsync(string email);

        /// <summary>
        /// Сохраняет новый email в БД. Если адрес уже занят, возвращает <see langword="false"/>.
        /// В этом случае у переданного объекта остаётся новый адрес, а в БД — прежний.
        /// </summary>
        Task<bool> TryChangeEmailAsync(User user, string email, CancellationToken ct);

        Task<User?> GetByEmailAsync(string email);
        
        Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default);

        /// <summary>
        /// Читает запись пользователя с блокировкой на обновление (UPDLOCK).
        /// Вызывайте внутри транзакции, чтобы блокировка сохранялась до конца операции.
        /// </summary>
        Task<User?> GetByIdForUpdateAsync(Guid id);
        
        Task SaveChangesAsync(CancellationToken ct);
        
        Task DeleteUserAsync(User user);
        
        Task AddPaymentMethodAsync(PaymentMethod paymentMethod, User user);
        
        Task<List<PaymentMethod>> GetUserPaymentMethodsAsync(User user);
        
        void SetDefaultPaymentMethod(PaymentMethod paymentMethod, User user);
        
        Task AddDeliveryAddressAsync(DeliveryAddress address, User user);
        
        Task<List<DeliveryAddress>> GetUserDeliveryAddressesAsync(User user);
        
        void SetDefaultDeliveryAddress(DeliveryAddress address, User user);
        
        Task<DeliveryAddress?> GetDeliveryAddressByIdAsync(Guid userId, Guid id);
        
        Task<PaymentMethod?> GetPaymentMethodByIdAsync(Guid userId, Guid id);
    }
}
