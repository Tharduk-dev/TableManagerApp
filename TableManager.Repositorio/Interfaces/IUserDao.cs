using TableManager.Modelo;

namespace TableManager.Repositorio.Interfaces;

public interface IUserDao
{
    Task<bool> AnyAsync();
    Task<User?> GetByUserNameAsync(string userName);
    Task InsertAsync(User user);
}