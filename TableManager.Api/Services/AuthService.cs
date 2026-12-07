using Microsoft.AspNetCore.Identity;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Services;

/// <summary>
/// Servicio de autenticación y gestión de credenciales.
/// Centraliza la comprobación de usuarios activos, la creación de cuentas y el cambio de contraseña
/// </summary>
/// <param name="userDao">DAO de acceso a los usuarios de la base de datos</param>
/// <param name="passwordHasher">Componente para generar y verificar hashes de contraseñas</param>
public class AuthService(IUserDao userDao, IPasswordHasher<User> passwordHasher)
{
    // Autenticar el inicio de sesión por nombre de usuario y contraseña
    public async Task<User?> AuthenticateAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username)) return null;
        var user = await userDao.GetByUserNameAsync(username);
        return VerifyCredentials(user, password) ? user : null;
    }

    // Confirmar la contraseña del usuario identificado por el JWT para operaciones sensibles
    public async Task<bool> ValidateCredentialsAsync(int id, string password)
    {
        var user = await userDao.GetByIdAsync(id);
        return VerifyCredentials(user, password);
    }

    // Crear una cuenta activa si el nombre de usuario no está ocupado
    public async Task<User?> CreateUserAsync(string username, string password)
    {
        // Eliminar espacios exteriores antes de comprobar si el nombre ya existe
        username = username.Trim();
        if (await userDao.GetByUserNameAsync(username) is not null) return null;

        var user = new User { UserName = username, IsActive = true };
        
        // Generar un hash de la contraseña antes de insertar la cuenta
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        await userDao.InsertAsync(user);
        return user;
    }

    // Cambiar la contraseña del usuario identificado por su ID tras verificar la actual
    public async Task<bool> ChangePasswordAsync(int id, string currentPassword, string newPassword)
    {
        var user = await userDao.GetByIdAsync(id);
        if (user is null) return false;
        if (!VerifyCredentials(user, currentPassword)) return false;
        
        // Sustituir el hash almacenado por el de la nueva contraseña
        user.PasswordHash = passwordHasher.HashPassword(user, newPassword);
        await userDao.UpdateAsync(user);
        return true;
    }

    // Reutilizar la misma comprobación en login y confirmaciones de contraseña
    private bool VerifyCredentials(User? user, string password)
    {
        if (user is null) return false;
        if (!user.IsActive) return false;
        if (string.IsNullOrWhiteSpace(password)) return false;

        // Verificar la contraseña introducida frente al hash almacenado; no se descifra el hash
        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return result != PasswordVerificationResult.Failed;
    }
}