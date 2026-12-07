using TableManager.Modelo;

namespace TableManager.Repositorio.Interfaces;

public interface IUserDao
{
    Task<bool> AnyAsync();
    Task<List<User>> GetAllAsync();
    Task<User?> GetByUserNameAsync(string userName);
    Task InsertAsync(User user);
    Task<User?> GetByIdAsync(int id);
    Task UpdateAsync(User user);
}