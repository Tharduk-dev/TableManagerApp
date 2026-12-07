using Microsoft.AspNetCore.Identity;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Services;

public class AuthService(IUserDao userDao, IPasswordHasher<User> passwordHasher)
{
    public async Task<bool> ValidateCredentialsAsync(string? username, string password)
    {
        if (string.IsNullOrWhiteSpace(username)) return false;
        if (string.IsNullOrWhiteSpace(password)) return false;

        var user = await userDao.GetByUserNameAsync(username);
        if (user is null) return false;
        if (!user.IsActive) return false;
        
        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result != PasswordVerificationResult.Failed;
    }

    public async Task<User?> CreateUserAsync(string username, string password)
    {
        username = username.Trim();
        if (await userDao.GetByUserNameAsync(username) is not null) return null;

        var user = new User { UserName = username, IsActive = true };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        await userDao.InsertAsync(user);
        return user;
    }

    public async Task<bool> ChangePasswordAsync(string? username, string currentPassword, string newPassword)
    {
        if (!await ValidateCredentialsAsync(username, currentPassword)) return false;

        var user = await userDao.GetByUserNameAsync(username!);
        if (user is null) return false;
        if (!user.IsActive) return false;
        
        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        await userDao.UpdateAsync(user);
        return true;
    }
}