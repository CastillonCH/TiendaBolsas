using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

public class BackupService(IDbContextFactory<AppDbContext> factory, IRutasApp rutas) : IBackupService
{
    public async Task<Resultado<string>> RealizarBackupAsync(string? carpetaDestino = null)
    {
        try
        {
            await using var db = await factory.CreateDbContextAsync();
            var config = await db.Configuraciones.FirstAsync();
            var carpeta = carpetaDestino ?? (string.IsNullOrWhiteSpace(config.CarpetaBackup) ? rutas.CarpetaBackups : config.CarpetaBackup);
            Directory.CreateDirectory(carpeta);
            var destino = Path.Combine(carpeta, $"tienda_{DateTime.Now:yyyyMMdd_HHmmss}.db");

            // Copia en caliente segura con la API de backup de SQLite.
            await using (var origen = new SqliteConnection($"Data Source={rutas.BaseDatos}"))
            await using (var copia = new SqliteConnection($"Data Source={destino};Pooling=False"))
            {
                await origen.OpenAsync();
                await copia.OpenAsync();
                origen.BackupDatabase(copia);
            }

            config.UltimoBackup = DateTime.Now;
            await db.SaveChangesAsync();

            // Conserva solo los 15 respaldos más recientes de la carpeta.
            foreach (var viejo in new DirectoryInfo(carpeta).GetFiles("tienda_*.db").OrderByDescending(f => f.CreationTime).Skip(15))
                viejo.Delete();

            return Resultado<string>.Ok(destino, $"Respaldo creado en {destino}");
        }
        catch (Exception ex)
        {
            return Resultado<string>.Falla($"No se pudo crear el respaldo: {ex.Message}");
        }
    }

    public async Task<Resultado> RestaurarAsync(string rutaRespaldo)
    {
        if (!File.Exists(rutaRespaldo)) return Resultado.Falla("No se encontró el archivo de respaldo.");
        try
        {
            await using (var cn = new SqliteConnection($"Data Source={rutaRespaldo};Mode=ReadOnly;Pooling=False"))
            {
                await cn.OpenAsync();
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('Configuraciones','Productos','Ventas')";
                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) < 3)
                    return Resultado.Falla("El archivo elegido no es un respaldo de este sistema.");
            }

            var seguridad = await RealizarBackupAsync();
            if (!seguridad.Exito) return Resultado.Falla(seguridad.Mensaje);

            SqliteConnection.ClearAllPools();
            foreach (var extra in new[] { "-wal", "-shm" })
                if (File.Exists(rutas.BaseDatos + extra)) File.Delete(rutas.BaseDatos + extra);
            File.Copy(rutaRespaldo, rutas.BaseDatos, overwrite: true);
            return Resultado.Ok("Respaldo restaurado. El sistema se reiniciará.");
        }
        catch (Exception ex)
        {
            return Resultado.Falla($"No se pudo restaurar: {ex.Message}");
        }
    }

    public async Task RespaldoAutomaticoSiCorrespondeAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var config = await db.Configuraciones.AsNoTracking().FirstAsync();
        if (config.UltimoBackup is null || config.UltimoBackup.Value.Date < DateTime.Today)
            await RealizarBackupAsync();
    }
}
