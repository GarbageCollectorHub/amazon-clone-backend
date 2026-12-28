using AMZN.Data.Entities;
using AMZN.DTOs.Account;
using AMZN.Repositories.Users;
using AMZN.Security.Passwords;
using AMZN.Services.Account;
using AMZN.Shared.Transactions;
using AMZN.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Integration.Account;

public class ProfileTests
{
    // Проверяем на SQL Server, что редактирование меняет только свой профиль.
    // Явный null удаляет телефон и дату рождения, но не меняет данные для входа.
    [LocalDbFact]
    public Task UpdateProfile_ClearsOptionalFieldsAndKeepsAccountData()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var user = new User
            {
                FirstName = "Alice", LastName = "Smith", Email = "alice@example.test",
                PasswordHash = "stored-hash", Role = UserRole.Admin,
                PhoneNumber = "+380501234567", BirthDate = new DateOnly(1994, 5, 15)
            };
            var other = new User
            {
                FirstName = "Jane", LastName = "Doe", Email = "jane@example.test", PasswordHash = "other-hash"
            };
            db.Users.AddRange(user, other);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var service = new AccountService(new UserRepository(db), new DeletedUserRepository(db),
                new EfTransactionManager(db), new PasswordHasher(), new UserRefreshTokenRepository(db));
            var request = new UpdateProfileRequestDto
            {
                FirstName = "Li", LastName = "Chen", PhoneNumber = null, BirthDate = null
            };

            var result = await service.UpdateProfileAsync(user.Id, request, default);
            Assert.NotNull(result);
            Assert.Equal("Li", result.FirstName);
            db.ChangeTracker.Clear();

            var profile = await service.GetProfileAsync(user.Id, default);
            Assert.NotNull(profile);
            Assert.Equal(user.Id, profile.Id);
            Assert.Equal("Li", profile.FirstName);
            Assert.Equal("Chen", profile.LastName);
            Assert.Null(profile.PhoneNumber);
            Assert.Null(profile.BirthDate);
            Assert.Equal("Admin", profile.Role);
            Assert.Equal(user.Email, profile.Email);
            Assert.Equal(user.CreatedAt, profile.CreatedAt);
            Assert.Equal(user.PasswordHash, (await db.Users.FindAsync(user.Id))!.PasswordHash);
            Assert.Equal("Jane", (await db.Users.FindAsync(other.Id))!.FirstName);
        });
    }
}
