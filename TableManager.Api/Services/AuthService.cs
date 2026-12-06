using Microsoft.AspNetCore.Identity;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Services;

public class AuthService(IUserDao userDao, IPasswordHasher<User> passwordHasher)
{
    public async Task<bool> ValidateCredentials(string? username, string password)
    {
        if (string.IsNullOrWhiteSpace(username)) return false;
        if (string.IsNullOrWhiteSpace(password)) return false;

        var user = await userDao.GetByUserNameAsync(username);
        if (user is null) return false;
        if (!user.IsActive) return false;
        
        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result != PasswordVerificationResult.Failed;
    }
}