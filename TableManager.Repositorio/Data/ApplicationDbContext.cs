using Microsoft.EntityFrameworkCore;

using TableManager.Modelo;

namespace TableManager.Repositorio.Data;

/// <summary>
/// Contexto de Entity Framework.
/// Representa las tablas de usuarios y premios Nobe y define su configuración mediante Code First
/// </summary>
/// <param name="options">Opciones del contexto, incluyendo el proveedor y la conexión a MariaDB</param>
public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options
    ) : DbContext(options)
{
    // Conjunto de entidades para operar sobre la tabla de usuarios
    public DbSet<User> UserData => Set<User>();
    
    // Conjunto de entidades para operar sobre la tabla de premios Nobel
    public DbSet<NobelDto> NobelData => Set<NobelDto>();

    // Definir las tablas, las claves y las restricciones que se reflejan en las migraciones
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configurar el nombre de la tabla y los campos obligatorios de los usuarios
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("user");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
            entity.Property(e => e.UserName).IsRequired().HasMaxLength(100);
            
            // Impedir nombres de usuario duplicados mediante un índice único en la base de datos
            entity.HasIndex(e => e.UserName).IsUnique();
            entity.Property(e => e.PasswordHash).IsRequired();
        });
        
        // Configurar la tabla nobel con un ID propio generado al insertar
        modelBuilder.Entity<NobelDto>(entity =>
        {
            entity.ToTable("nobel");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
        });
    }
    
    
    
    
    

}