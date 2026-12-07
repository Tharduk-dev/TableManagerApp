using Microsoft.EntityFrameworkCore;
using TableManager.Modelo;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Repositorio;

public class UserDao(ApplicationDbContext context) : IUserDao
{
    public async Task<bool> AnyAsync()
    {
        return await context.UserData.AnyAsync();
    }

    public async Task<List<User>> GetAllAsync()
    {
        return await context.UserData.AsNoTracking().OrderBy(u =>  u.UserName).ToListAsync();
    }
    
    public async Task<User?> GetByUserNameAsync(string userName)
    {
        return await context.UserData.AsNoTracking().FirstOrDefaultAsync(x => x.UserName == userName);
    }

    public async Task InsertAsync(User user)
    {
        context.UserData.Add(user);
        await context.SaveChangesAsync();
    }

    public async Task<User?> GetByIdAsync(int id)
    {
        return await context.UserData.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    public async Task UpdateAsync(User user)
    {
        context.UserData.Update(user);
        await context.SaveChangesAsync();
    }
}