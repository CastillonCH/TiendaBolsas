using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

public class InventarioService(IDbContextFactory<AppDbContext> factory, Sesion sesion) : IInventarioService
{
    public async Task<List<MovimientoStock>> KardexAsync(int productoId, int maximo = 200)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.MovimientosStock.AsNoTracking().Include(m => m.Usuario)
            .Where(m => m.ProductoId == productoId)
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
            .Take(maximo).ToListAsync();
    }

    public async Task<Resultado> AjustarAsync(int productoId, TipoMovimientoStock tipo, int unidades, string motivo)
    {
        if (unidades <= 0) return Resultado.Falla("La cantidad debe ser mayor a cero.");
        if (string.IsNullOrWhiteSpace(motivo)) return Resultado.Falla("Indica el motivo del ajuste.");
        if (tipo is not (TipoMovimientoStock.AjustePositivo or TipoMovimientoStock.AjusteNegativo or TipoMovimientoStock.Merma))
            return Resultado.Falla("Tipo de ajuste no válido.");

        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Productos.FindAsync(productoId);
        if (p is null) return Resultado.Falla("Producto no encontrado.");

        var delta = tipo == TipoMovimientoStock.AjustePositivo ? unidades : -unidades;
        if (p.StockUnidades + delta < 0) return Resultado.Falla($"No hay suficiente stock. Stock actual: {p.StockUnidades:N0}.");

        p.StockUnidades += delta;
        db.MovimientosStock.Add(new MovimientoStock
        {
            ProductoId = p.Id, Tipo = tipo, Cantidad = delta, StockResultante = p.StockUnidades,
            Referencia = motivo.Trim(), UsuarioId = sesion.UsuarioActual?.Id
        });
        await db.SaveChangesAsync();
        return Resultado.Ok("Ajuste registrado.");
    }

    public async Task<List<Producto>> StockBajoAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Productos.AsNoTracking().Include(p => p.Categoria)
            .Where(p => p.Activo && p.StockUnidades <= p.StockMinimo)
            .OrderBy(p => p.StockUnidades).ToListAsync();
    }
}
