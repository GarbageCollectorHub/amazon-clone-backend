using AMZN.Data;
using AMZN.Data.Entities;
using Microsoft.Data.SqlClient;
using AMZN.Repositories.Users;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Users
{
    public class UserRepository : IUserRepository
    {
        private readonly DataContext _db;

        public UserRepository(DataContext db)
        {
            _db = db;
        }


        public async Task<bool> IsEmailTakenAsync(string email)
        {
            return await _db.Users.AsNoTracking().AnyAsync(x => x.Email == email);
        }

        public async Task<bool> TryChangeEmailAsync(User user, string email, CancellationToken ct)
        {
            user.Email = email;
            try
            {
                await _db.SaveChangesAsync(ct);
                return true;
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Без Detach при повторной загрузке профиля EF вернёт тот же объект
                // с адресом, который не удалось сохранить.
                _db.Entry(user).State = EntityState.Detached;
                return false;
            }
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            // При входе сверяем эти данные с повторным чтением под блокировкой.
            // Если EF отслеживает пользователя, оба запроса могут вернуть один и тот же объект.
            return await _db.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == email);
        }

        public async Task AddUserAsync(User user)
        {
            await _db.Users.AddAsync(user);
            await _db.SaveChangesAsync();
        }

        public async Task<User?> GetUserByIdAsync(Guid id, CancellationToken ct = default)
        {
            return await _db.Users.FirstOrDefaultAsync(x => x.Id == id, ct);
        }

        public Task<User?> GetByIdForUpdateAsync(Guid id)
        {
            return _db.Users
                .FromSqlInterpolated($"SELECT * FROM [AMZN].[Users] WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
                .FirstOrDefaultAsync();
        }

        public async Task SaveChangesAsync(CancellationToken ct)
        {
            await _db.SaveChangesAsync(ct);
        }

        public async Task DeleteUserAsync(User user)
        {
            _db.Users.Remove(user);
            await _db.SaveChangesAsync();
        }

        public async Task AddPaymentMethodAsync(PaymentMethod paymentMethod, User user)
        {
            await _db.PaymentMethods.AddAsync(paymentMethod);
            user.PaymentMethods.Add(paymentMethod);
            await _db.SaveChangesAsync();
        }
        
        public async Task<List<PaymentMethod>> GetUserPaymentMethodsAsync(User user)
        {
            return await _db.PaymentMethods.Where(x => x.UserId == user.Id).ToListAsync();
        }
        
        public void SetDefaultPaymentMethod(PaymentMethod paymentMethod, User user)
        {
            paymentMethod.IsDefault = true;
            foreach (var pm in user.PaymentMethods)
            {
                if (pm.IsDefault && pm.Id != paymentMethod.Id)
                { 
                    pm.IsDefault = false;
                }
            }
        }

        public async Task AddDeliveryAddressAsync(DeliveryAddress address, User user)
        {
            await _db.DeliveryAddresses.AddAsync(address);
            user.DeliveryAddresses.Add(address);
            await _db.SaveChangesAsync();
        }

        public async Task<List<DeliveryAddress>> GetUserDeliveryAddressesAsync(User user)
        {
            return await _db.DeliveryAddresses.Where(x => x.UserId == user.Id).ToListAsync();
        }
        
        public void SetDefaultDeliveryAddress(DeliveryAddress address, User user)
        {
            address.IsDefault = true;
            foreach (var ad in user.DeliveryAddresses)
            {
                if (ad.IsDefault && ad.Id != address.Id)
                { 
                    ad.IsDefault = false;
                }
            }
        }

        public Task<DeliveryAddress?> GetDeliveryAddressByIdAsync(Guid userId, Guid id)
        {
            return _db.DeliveryAddresses.FirstOrDefaultAsync(x => x.UserId == userId && x.Id == id);
        }

        public Task<PaymentMethod?> GetPaymentMethodByIdAsync(Guid userId, Guid id)
        {
            return _db.PaymentMethods.FirstOrDefaultAsync(x => x.UserId == userId && x.Id == id);
        }
    }
}
