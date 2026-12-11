using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

public class CompraService(IDbContextFactory<AppDbContext> factory, Sesion sesion) : ICompraService
{
    public async Task<List<Compra>> ListarAsync(DateTime desde, DateTime hasta)
    {
        await using var db = await factory.CreateDbContextAsync();
        var fin = hasta.Date.AddDays(1);
        return await db.Compras.AsNoTracking().Include(c => c.Proveedor).Include(c => c.Usuario)
            .Include(c => c.Detalles).ThenInclude(d => d.Producto)
            .Where(c => c.Fecha >= desde.Date && c.Fecha < fin)
            .OrderByDescending(c => c.Fecha).ToListAsync();
    }

    public async Task<Resultado<Compra>> RegistrarAsync(CompraRequest r)
    {
        if (r.ProveedorId <= 0) return Resultado<Compra>.Falla("Selecciona un proveedor.");
        if (r.Items.Count == 0) return Resultado<Compra>.Falla("Agrega al menos un producto.");
        if (r.Items.Any(i => i.Cantidad <= 0 || i.CostoPresentacion < 0))
            return Resultado<Compra>.Falla("Revisa cantidades y costos.");

        await using var db = await factory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        var compra = new Compra
        {
            ProveedorId = r.ProveedorId, NumeroDocumento = r.NumeroDocumento, Fecha = r.Fecha,
            UsuarioId = sesion.UsuarioIdRequerido
        };

        foreach (var item in r.Items)
        {
            var producto = await db.Productos.Include(p => p.Presentaciones).FirstOrDefaultAsync(p => p.Id == item.ProductoId);
            var pres = producto?.Presentaciones.FirstOrDefault(p => p.Id == item.PresentacionId);
            if (producto is null || pres is null) return Resultado<Compra>.Falla("Producto o presentación no encontrada.");

            var unidades = item.Cantidad * pres.Factor;
            var subtotal = CalculadoraPrecios.Redondear(item.Cantidad * item.CostoPresentacion);
            var costoUnitario = pres.Factor == 0 ? 0 : item.CostoPresentacion / pres.Factor;

            // Costo promedio ponderado
            var stockPrevio = Math.Max(producto.StockUnidades, 0);
            var totalUnidades = stockPrevio + unidades;
            if (totalUnidades > 0)
                producto.CostoUnitario = Math.Round((producto.CostoUnitario * stockPrevio + costoUnitario * unidades) / totalUnidades, 4);

            producto.StockUnidades += unidades;
            compra.Detalles.Add(new DetalleCompra
            {
                ProductoId = producto.Id, PresentacionId = pres.Id, Cantidad = item.Cantidad,
                CostoPresentacion = item.CostoPresentacion, Subtotal = subtotal, UnidadesBase = unidades
            });
            db.MovimientosStock.Add(new MovimientoStock
            {
                ProductoId = producto.Id, Tipo = TipoMovimientoStock.Entrada, Cantidad = unidades,
                StockResultante = producto.StockUnidades, Referencia = $"Compra {r.NumeroDocumento}".Trim(),
                UsuarioId = compra.UsuarioId
            });
        }
        compra.Total = compra.Detalles.Sum(d => d.Subtotal);
        db.Compras.Add(compra);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Resultado<Compra>.Ok(compra, $"Compra registrada por S/ {compra.Total:N2}. Stock actualizado.");
    }
}
