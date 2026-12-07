using Microsoft.EntityFrameworkCore;
using TableManager.Modelo;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Repositorio;

/// <summary>
/// Implementación del DAO de usuarios mediante Entity Framework
/// La gestión de usuarios no depende del modo de persistencia de los premios Nobel
/// </summary>
/// <param name="context">Contexto de Entity Framework del ámbito de la petición</param>
public class UserDao(ApplicationDbContext context) : IUserDao
{
    // Comprobar si existe alguna cuenta, sin cargar la tabla completa
    public async Task<bool> AnyAsync()
    {
        return await context.UserData.AnyAsync();
    }

    // Consultar los usuarios ordenados por nombre, sin seguimiento de cambios
    public async Task<List<User>> GetAllAsync()
    {
        return await context.UserData.AsNoTracking().OrderBy(u =>  u.UserName).ToListAsync();
    }
    
    // Buscar una cuenta por su nombre para autenticar o comprobar duplicados
    public async Task<User?> GetByUserNameAsync(string userName)
    {
        return await context.UserData.AsNoTracking().FirstOrDefaultAsync(x => x.UserName == userName);
    }

    // Añadir una nueva entidad de usuario y persistirla inmediatamente
    public async Task InsertAsync(User user)
    {
        context.UserData.Add(user);
        await context.SaveChangesAsync();
    }

    // Buscar la cuenta por su ID; devolver null si no existe
    public async Task<User?> GetByIdAsync(int id)
    {
        return await context.UserData.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    // Guardar modificaciones de la cuenta, como el estado o el hash de contraseña
    public async Task UpdateAsync(User user)
    {
        context.UserData.Update(user);
        await context.SaveChangesAsync();
    }
}