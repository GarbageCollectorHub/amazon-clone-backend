using AMZN.Data;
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

public class AccountChangeTests
{
    private const string Original = "Example1234";
    private const string Updated = "Changed5678";
    private readonly PasswordHasher _hasher = new();

    // Новый email сохраняется в нижнем регистре. Обе сессии владельца больше нельзя
    // продлить, а refresh-токен другого пользователя остаётся действительным.
    [LocalDbFact]
    public Task ChangeEmail_RevokesOnlyOwnSessions() => LocalDatabase.RunAsync(async db =>
    {
        var user = await SeedAsync(db);
        var service = CreateService(db);
        Assert.Equal(AccountChangeResult.Success, await service.ChangeEmailAsync(user.Id, new()
        {
            CurrentPassword = Original, NewEmail = "New@Example.test"
        }, default));
        db.ChangeTracker.Clear();
        var saved = await db.Users.SingleAsync(x => x.Id == user.Id);
        Assert.Equal("new@example.test", saved.Email);
        Assert.Equal(user.PasswordHash, saved.PasswordHash);
        Assert.Equal(2, await db.UserRefreshTokens.CountAsync(t => t.UserId == user.Id && t.IsRevoked));
        Assert.True(await db.UserRefreshTokens.AnyAsync(t => t.UserId != user.Id && !t.IsRevoked));
    });

    // Если email занят, при повторном чтении в том же DbContext получаем прежний адрес.
    // Ни один refresh-токен не должен быть отозван.
    [LocalDbFact]
    public Task DuplicateEmail_KeepsProfileAndSessions() => LocalDatabase.RunAsync(async db =>
    {
        var user = await SeedAsync(db);
        var error = await CreateService(db).ChangeEmailAsync(user.Id, new()
        {
            CurrentPassword = Original, NewEmail = "OTHER@example.test"
        }, default);
        Assert.Equal(AccountChangeResult.EmailTaken, error);
        Assert.Equal(user.Email, (await db.Users.FindAsync(user.Id))!.Email);
        Assert.False(await db.UserRefreshTokens.AnyAsync(t => t.IsRevoked));
    });

    // Смена пароля заменяет хеш и отзывает оба refresh-токена владельца.
    [LocalDbFact]
    public Task ChangePassword_ReplacesHashAndRevokesSessions() => LocalDatabase.RunAsync(async db =>
    {
        var user = await SeedAsync(db);
        var request = new ChangePasswordRequestDto
        {
            CurrentPassword = Original, NewPassword = Updated, ConfirmNewPassword = Updated
        };
        Assert.Equal(AccountChangeResult.Success, await CreateService(db).ChangePasswordAsync(user.Id, request, default));
        db.ChangeTracker.Clear();
        var saved = await db.Users.SingleAsync(x => x.Id == user.Id);
        Assert.False(_hasher.VerifyPassword(Original, saved.PasswordHash));
        Assert.True(_hasher.VerifyPassword(Updated, saved.PasswordHash));
        Assert.Equal(2, await db.UserRefreshTokens.CountAsync(t => t.IsRevoked));
        Assert.False(await db.UserRefreshTokens.AnyAsync(t => t.UserId != user.Id && t.IsRevoked));
    });

    // Даже администратор должен подтвердить удаление текущим паролем.
    // После подтверждения удаляются его аккаунт и токены, второй аккаунт остаётся в БД.
    [LocalDbFact]
    public Task DeleteAccount_VerifiesPasswordBeforeDeleting() => LocalDatabase.RunAsync(async db =>
    {
        var user = await SeedAsync(db);
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.Admin));
        var accounts = CreateService(db);

        var result = await accounts.DeleteUserAsync(user.Id, "Wrong123");
        Assert.Equal(AccountChangeResult.IncorrectPassword, result);
        Assert.True(await db.Users.AnyAsync(u => u.Id == user.Id));
        Assert.False(await db.DeletedUsers.AnyAsync());
        Assert.Equal(3, await db.UserRefreshTokens.CountAsync());

        Assert.Equal(AccountChangeResult.Success, await accounts.DeleteUserAsync(user.Id, Original));
        Assert.False(await db.Users.AnyAsync(u => u.Id == user.Id));
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.False(await db.UserRefreshTokens.AnyAsync(t => t.UserId == user.Id));
    });

    // У владельца две сессии, у второго пользователя одна. Так заметим, если сервис
    // отзовёт только один токен владельца или затронет чужую сессию.
    private async Task<User> SeedAsync(DataContext db)
    {
        var user = new User { FirstName = "Jane", LastName = "Smith", Email = "owner@example.test", PasswordHash = _hasher.HashPassword(Original) };
        var other = new User { FirstName = "Alex", LastName = "Smith", Email = "other@example.test", PasswordHash = "unused" };
        foreach (var owner in new[] { user, user, other })
            db.UserRefreshTokens.Add(new UserRefreshToken
            {
                User = owner, TokenHash = Guid.NewGuid().ToString(), ExpiresAt = DateTime.UtcNow.AddDays(1)
            });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return user;
    }

    private AccountService CreateService(DataContext db) =>
        new(new UserRepository(db), new DeletedUserRepository(db), new EfTransactionManager(db),
            _hasher, new UserRefreshTokenRepository(db));
}
