using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TiendaBolsas.Data;

/// <summary>Solo para "dotnet ef migrations": crea el contexto sin arrancar la aplicación.</summary>
public class FabricaDisenio : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=disenio.db").Options);
}
