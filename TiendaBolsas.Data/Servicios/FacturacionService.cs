using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

/// <summary>Cola de envío: las ventas se registran siempre (aunque no haya internet) y se envían después.</summary>
public class FacturacionService(IDbContextFactory<AppDbContext> factory, IFacturadorFactory facturadores) : IFacturacionService
{
    private readonly SemaphoreSlim _candado = new(1, 1);
    private const int MaxIntentos = 10;

    public async Task<int> ProcesarPendientesAsync(CancellationToken ct = default)
    {
        if (!await _candado.WaitAsync(0, ct)) return 0;
        try
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            var pendientes = await db.Comprobantes
                .Where(c => (c.Estado == EstadoComprobante.Pendiente || c.Estado == EstadoComprobante.Error) && c.Intentos < MaxIntentos)
                .Select(c => c.VentaId).ToListAsync(ct);
            if (pendientes.Count == 0) return 0;

            var facturador = await facturadores.CrearAsync();
            var config = await db.Configuraciones.AsNoTracking().FirstAsync(ct);
            var procesados = 0;
            foreach (var ventaId in pendientes)
            {
                if (ct.IsCancellationRequested) break;
                await EnviarAsync(db, facturador, config, ventaId, ct);
                procesados++;
            }
            return procesados;
        }
        finally
        {
            _candado.Release();
        }
    }

    public async Task<Resultado> ReenviarAsync(int ventaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var config = await db.Configuraciones.AsNoTracking().FirstAsync();
        var facturador = await facturadores.CrearAsync();
        var comp = await EnviarAsync(db, facturador, config, ventaId, CancellationToken.None);
        if (comp is null) return Resultado.Falla("La venta no tiene comprobante electrónico.");
        return comp.Estado == EstadoComprobante.Aceptado
            ? Resultado.Ok(comp.EsPrueba ? "Comprobante generado en modo de prueba (no se envió a SUNAT)." : "Comprobante aceptado por SUNAT.")
            : Resultado.Falla($"Estado: {comp.Estado}. {comp.Mensaje}");
    }

    private static async Task<ComprobanteElectronico?> EnviarAsync(AppDbContext db, IFacturadorElectronico facturador,
        Configuracion config, int ventaId, CancellationToken ct)
    {
        var venta = await db.Ventas.Include(v => v.Cliente).Include(v => v.Detalles).ThenInclude(d => d.Producto)
            .Include(v => v.Comprobante).AsSplitQuery().FirstOrDefaultAsync(v => v.Id == ventaId, ct);
        if (venta?.Comprobante is null || venta.Comprobante.Estado is EstadoComprobante.Aceptado or EstadoComprobante.Anulado)
            return venta?.Comprobante;

        var doc = ConstruirDocumento(venta, config);
        RespuestaEmision resp;
        try
        {
            resp = await facturador.EmitirAsync(doc, ct);
        }
        catch (Exception ex)
        {
            resp = new RespuestaEmision(EstadoComprobante.Error, $"Sin conexión con el OSE/PSE: {ex.Message}");
        }

        var c = venta.Comprobante;
        if (resp.Estado == EstadoComprobante.Pendiente)   // sin proveedor: no cuenta como intento
        {
            c.Mensaje = resp.Mensaje;
            await db.SaveChangesAsync(ct);
            return c;
        }
        c.Intentos++;
        c.EsPrueba = facturador.EsPrueba;
        c.FechaEnvio = DateTime.Now;
        c.Estado = resp.Estado;
        c.Mensaje = resp.Mensaje;
        c.Hash = resp.Hash ?? c.Hash;
        c.CadenaQr = resp.CadenaQr ?? ReglasComprobante.CadenaQr(config, venta);
        c.EnlacePdf = resp.EnlacePdf ?? c.EnlacePdf;
        await db.SaveChangesAsync(ct);
        return c;
    }

    public static DocumentoElectronico ConstruirDocumento(Venta venta, Configuracion config)
    {
        var lineas = venta.Detalles.Select(d =>
        {
            var totalLinea = d.Subtotal;
            var valorTotal = config.AfectoIgv
                ? CalculadoraPrecios.Redondear(totalLinea / (1 + config.PorcentajeIgv / 100m))
                : totalLinea;
            var valorUnit = config.AfectoIgv ? CalculadoraImpuestos.ValorSinIgv(d.PrecioUnitario, config.PorcentajeIgv) : d.PrecioUnitario;
            return new LineaDocumentoElectronico(d.Producto?.Codigo ?? d.ProductoId.ToString(), d.Descripcion, d.Cantidad,
                valorUnit, d.PrecioUnitario, valorTotal, totalLinea - valorTotal, totalLinea);
        }).ToList();

        var cliente = venta.Cliente!;
        return new DocumentoElectronico(
            venta.TipoComprobante, venta.Serie, venta.Numero, venta.Fecha,
            cliente.TipoDocumento, cliente.NumeroDocumento ?? "-", cliente.Nombre, cliente.Direccion,
            config.AfectoIgv, config.PorcentajeIgv, venta.OpGravada, venta.OpExonerada, venta.Igv, venta.Total, lineas);
    }
}
