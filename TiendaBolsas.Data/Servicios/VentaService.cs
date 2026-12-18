using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

public class VentaService(IDbContextFactory<AppDbContext> factory, Sesion sesion, IFacturadorFactory facturadores) : IVentaService
{
    public async Task<Resultado<Venta>> RegistrarAsync(VentaRequest r)
    {
        if (sesion.CajaActual is null) return Resultado<Venta>.Falla("Primero abre la caja para poder vender.");
        if (r.Items.Count == 0) return Resultado<Venta>.Falla("El carrito está vacío.");
        if (r.Items.Any(i => i.Cantidad <= 0 || i.PrecioUnitario < 0))
            return Resultado<Venta>.Falla("Hay productos con cantidad o precio no válido.");
        if (r.Items.Any(i => i.Cantidad != Math.Floor(i.Cantidad)))
            return Resultado<Venta>.Falla("Las cantidades deben ser números enteros.");

        var total = CalculadoraPrecios.Redondear(r.Items.Sum(i => i.Cantidad * i.PrecioUnitario));
        if (total <= 0) return Resultado<Venta>.Falla("El total debe ser mayor a cero.");

        var pagado = r.Pagos.Sum(p => p.Monto);
        if (pagado + 0.001m < total) return Resultado<Venta>.Falla($"Falta pagar S/ {total - pagado:N2}.");
        var noEfectivo = r.Pagos.Where(p => p.Medio != MedioPago.Efectivo).Sum(p => p.Monto);
        if (noEfectivo > total + 0.001m) return Resultado<Venta>.Falla("Solo el pago en efectivo puede generar vuelto.");
        var vuelto = CalculadoraPrecios.Redondear(pagado - total);

        await using var db = await factory.CreateDbContextAsync();
        var config = await db.Configuraciones.AsNoTracking().FirstAsync();
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == r.ClienteId);
        if (cliente is null) return Resultado<Venta>.Falla("Cliente no encontrado.");

        var errorComprobante = ReglasComprobante.Validar(r.TipoComprobante, cliente, total, config);
        if (errorComprobante is not null) return Resultado<Venta>.Falla(errorComprobante);

        var credito = r.Pagos.Where(p => p.Medio == MedioPago.Credito).Sum(p => p.Monto);
        if (credito > 0)
        {
            if (cliente.EsVarios) return Resultado<Venta>.Falla("Para vender al crédito selecciona un cliente registrado.");
            if (cliente.LimiteCredito > 0 && cliente.SaldoDeuda + credito > cliente.LimiteCredito)
                return Resultado<Venta>.Falla($"Supera el límite de crédito del cliente (S/ {cliente.LimiteCredito:N2}). Deuda actual: S/ {cliente.SaldoDeuda:N2}.");
        }

        await using var tx = await db.Database.BeginTransactionAsync();

        var serie = await db.Series.FirstAsync(s => s.TipoComprobante == r.TipoComprobante);
        serie.UltimoNumero++;

        var totales = CalculadoraImpuestos.Calcular(total, config.AfectoIgv, config.PorcentajeIgv);
        var venta = new Venta
        {
            Fecha = DateTime.Now, ClienteId = cliente.Id, UsuarioId = sesion.UsuarioIdRequerido, CajaId = sesion.CajaActual.Id,
            TipoComprobante = r.TipoComprobante, Serie = serie.Codigo, Numero = serie.UltimoNumero,
            OpGravada = totales.OpGravada, OpExonerada = totales.OpExonerada, Igv = totales.Igv, Total = totales.Total,
            Vuelto = vuelto
        };

        var ids = r.Items.Select(i => i.ProductoId).Distinct().ToList();
        var productos = await db.Productos.Include(p => p.Presentaciones).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

        foreach (var item in r.Items)
        {
            if (!productos.TryGetValue(item.ProductoId, out var producto)) return Resultado<Venta>.Falla("Producto no encontrado.");
            var pres = producto.Presentaciones.FirstOrDefault(p => p.Id == item.PresentacionId);
            if (pres is null) return Resultado<Venta>.Falla($"Presentación no encontrada para {producto.Nombre}.");

            var unidades = (int)Math.Round(item.Cantidad * pres.Factor, MidpointRounding.AwayFromZero);
            if (producto.StockUnidades < unidades)
                return Resultado<Venta>.Falla($"Stock insuficiente de {producto.Nombre}. Disponible: {producto.StockUnidades:N0} und.");

            producto.StockUnidades -= unidades;
            venta.Detalles.Add(new DetalleVenta
            {
                ProductoId = producto.Id, PresentacionId = pres.Id, Descripcion = item.Descripcion,
                Cantidad = item.Cantidad, PrecioUnitario = item.PrecioUnitario,
                Subtotal = CalculadoraPrecios.Redondear(item.Cantidad * item.PrecioUnitario),
                UnidadesBase = unidades, CostoUnitarioBase = producto.CostoUnitario
            });
            db.MovimientosStock.Add(new MovimientoStock
            {
                Producto = producto, Tipo = TipoMovimientoStock.Venta, Cantidad = -unidades,
                StockResultante = producto.StockUnidades, Referencia = venta.NumeroCompleto, UsuarioId = venta.UsuarioId
            });
        }

        foreach (var p in r.Pagos.Where(p => p.Monto > 0))
        {
            var monto = p.Medio == MedioPago.Efectivo ? p.Monto - vuelto : p.Monto;
            if (monto > 0) venta.Pagos.Add(new Pago { Medio = p.Medio, Monto = CalculadoraPrecios.Redondear(monto), Referencia = p.Referencia });
        }

        if (r.TipoComprobante != TipoComprobante.NotaVenta)
            venta.Comprobante = new ComprobanteElectronico { Estado = EstadoComprobante.Pendiente };

        db.Ventas.Add(venta);
        await db.SaveChangesAsync();

        if (credito > 0)
        {
            cliente.SaldoDeuda = CalculadoraPrecios.Redondear(cliente.SaldoDeuda + credito);
            db.MovimientosCredito.Add(new MovimientoCredito
            {
                ClienteId = cliente.Id, Tipo = TipoMovimientoCredito.Cargo, Monto = credito, SaldoResultante = cliente.SaldoDeuda,
                VentaId = venta.Id, Nota = $"Venta {venta.NumeroCompleto}", UsuarioId = venta.UsuarioId
            });
            await db.SaveChangesAsync();
        }

        await tx.CommitAsync();
        venta.Cliente = cliente;
        return Resultado<Venta>.Ok(venta, $"Venta {venta.NumeroCompleto} registrada.");
    }

    public async Task<Venta?> ObtenerAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Ventas.AsNoTracking()
            .Include(v => v.Cliente).Include(v => v.Usuario).Include(v => v.Detalles)
            .Include(v => v.Pagos).Include(v => v.Comprobante)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.Id == id);
    }

    public async Task<List<Venta>> ListarAsync(DateTime desde, DateTime hasta, string? filtro = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var fin = hasta.Date.AddDays(1);
        var q = db.Ventas.AsNoTracking().Include(v => v.Cliente).Include(v => v.Usuario).Include(v => v.Comprobante).Include(v => v.Pagos)
            .Where(v => v.Fecha >= desde.Date && v.Fecha < fin);
        if (!string.IsNullOrWhiteSpace(filtro))
        {
            var f = filtro.Trim().ToLower();
            var numero = int.TryParse(f.Split('-').Last(), out var n) ? n : -1;
            q = q.Where(v => v.Cliente!.Nombre.ToLower().Contains(f) || v.Numero == numero
                             || (v.Cliente.NumeroDocumento != null && v.Cliente.NumeroDocumento.Contains(f)));
        }
        return await q.OrderByDescending(v => v.Fecha).AsSplitQuery().ToListAsync();
    }

    public async Task<Resultado> AnularAsync(int ventaId, string motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo)) return Resultado.Falla("Indica el motivo de la anulación.");
        if (!sesion.EsAdministrador) return Resultado.Falla("Solo un administrador puede anular ventas.");

        await using var db = await factory.CreateDbContextAsync();
        var venta = await db.Ventas.Include(v => v.Detalles).Include(v => v.Pagos).Include(v => v.Comprobante).Include(v => v.Cliente)
            .FirstOrDefaultAsync(v => v.Id == ventaId);
        if (venta is null) return Resultado.Falla("Venta no encontrada.");
        if (venta.Estado == EstadoVenta.Anulada) return Resultado.Falla("La venta ya está anulada.");

        // Si SUNAT ya la aceptó, primero se comunica la baja (los de prueba nunca llegaron a SUNAT).
        if (venta.Comprobante is { Estado: EstadoComprobante.Aceptado, EsPrueba: false })
        {
            var facturador = await facturadores.CrearAsync();
            var resp = await facturador.AnularAsync(venta.TipoComprobante, venta.Serie, venta.Numero, motivo);
            if (resp.Estado != EstadoComprobante.Anulado)
                return Resultado.Falla($"SUNAT/OSE no aceptó la anulación: {resp.Mensaje}");
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        venta.Estado = EstadoVenta.Anulada;
        venta.MotivoAnulacion = motivo.Trim();
        if (venta.Comprobante is not null)
        {
            venta.Comprobante.Estado = EstadoComprobante.Anulado;
            venta.Comprobante.Mensaje = $"Anulado: {motivo}";
        }

        foreach (var d in venta.Detalles)
        {
            var p = await db.Productos.FindAsync(d.ProductoId);
            if (p is null) continue;
            p.StockUnidades += d.UnidadesBase;
            db.MovimientosStock.Add(new MovimientoStock
            {
                ProductoId = p.Id, Tipo = TipoMovimientoStock.AnulacionVenta, Cantidad = d.UnidadesBase,
                StockResultante = p.StockUnidades, Referencia = $"Anulación {venta.NumeroCompleto}", UsuarioId = sesion.UsuarioActual?.Id
            });
        }

        var credito = venta.Pagos.Where(p => p.Medio == MedioPago.Credito).Sum(p => p.Monto);
        if (credito > 0 && venta.Cliente is not null)
        {
            venta.Cliente.SaldoDeuda = Math.Max(0, CalculadoraPrecios.Redondear(venta.Cliente.SaldoDeuda - credito));
            db.MovimientosCredito.Add(new MovimientoCredito
            {
                ClienteId = venta.ClienteId, Tipo = TipoMovimientoCredito.Abono, Monto = credito,
                SaldoResultante = venta.Cliente.SaldoDeuda, VentaId = venta.Id,
                Nota = $"Anulación de {venta.NumeroCompleto}", UsuarioId = sesion.UsuarioIdRequerido
            });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Resultado.Ok($"Venta {venta.NumeroCompleto} anulada y stock devuelto.");
    }
}
