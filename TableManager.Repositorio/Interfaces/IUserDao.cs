using TableManager.Modelo;

namespace TableManager.Repositorio.Interfaces;

/// <summary>
/// Contrato de acceso a los usuarios, cuya persistencia permanece conectada a MariaDB
/// </summary>
public interface IUserDao
{
    // Comprobar si existe alguna cuenta; se usa durante el arranque inicial
    Task<bool> AnyAsync();
    Task<List<User>> GetAllAsync();
    Task<User?> GetByUserNameAsync(string userName);
    Task InsertAsync(User user);
    Task<User?> GetByIdAsync(int id);
    Task UpdateAsync(User user);
}