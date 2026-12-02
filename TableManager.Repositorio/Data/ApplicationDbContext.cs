using Microsoft.EntityFrameworkCore;

using TableManager.Modelo;

namespace TableManager.Repositorio.Data;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options
    ) : DbContext(options)
{
    public DbSet<NobelDto> NobelData => Set<NobelDto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<NobelDto>(entity =>
        {
            entity.ToTable("nobel");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).ValueGeneratedOnAdd();
        });
    }
    
    
    
    
    

}