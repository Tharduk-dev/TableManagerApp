using Microsoft.AspNetCore.Identity;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Services;

public class AuthService(IUserDao userDao, IPasswordHasher<User> passwordHasher)
{
    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;
        var user = await userDao.GetByUserNameAsync(username);
        return VerifyCredentials(user, password) ? user : null;
    }

    public async Task<bool> ValidateCredentialsAsync(int id, string password)
    {
        var user = await userDao.GetByIdAsync(id);
        return VerifyCredentials(user, password);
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

    public async Task<bool> ChangePasswordAsync(int id, string currentPassword, string newPassword)
    {
        var user = await userDao.GetByIdAsync(id);
        if (user is null) return false;
        if (!VerifyCredentials(user, currentPassword)) return false;
        
        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        await userDao.UpdateAsync(user);
        return true;
    }

    private bool VerifyCredentials(User? user, string password)
    {
        if (user is null) return false;
        if (!user.IsActive) return false;
        if (string.IsNullOrWhiteSpace(password)) return false;

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result != PasswordVerificationResult.Failed;
    }
}