using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

public class CajaService(IDbContextFactory<AppDbContext> factory, Sesion sesion) : ICajaService
{
    public async Task<Caja?> CajaAbiertaAsync(int usuarioId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Cajas.AsNoTracking().FirstOrDefaultAsync(c => c.UsuarioId == usuarioId && c.Estado == EstadoCaja.Abierta);
    }

    public async Task<Resultado<Caja>> AbrirAsync(decimal montoInicial)
    {
        if (montoInicial < 0) return Resultado<Caja>.Falla("El monto inicial no puede ser negativo.");
        var usuarioId = sesion.UsuarioIdRequerido;
        if (await CajaAbiertaAsync(usuarioId) is not null) return Resultado<Caja>.Falla("Ya tienes una caja abierta.");

        await using var db = await factory.CreateDbContextAsync();
        var caja = new Caja { UsuarioId = usuarioId, MontoInicial = montoInicial };
        db.Cajas.Add(caja);
        await db.SaveChangesAsync();
        sesion.CajaActual = caja;
        sesion.NotificarCajaCambiada();
        return Resultado<Caja>.Ok(caja, $"Caja abierta con S/ {montoInicial:N2}.");
    }

    public async Task<Resultado> RegistrarMovimientoAsync(TipoMovimientoCaja tipo, decimal monto, string concepto)
    {
        if (sesion.CajaActual is null) return Resultado.Falla("No hay caja abierta.");
        if (monto <= 0) return Resultado.Falla("El monto debe ser mayor a cero.");
        if (string.IsNullOrWhiteSpace(concepto)) return Resultado.Falla("Indica el concepto.");
        if (tipo == TipoMovimientoCaja.Egreso)
        {
            var resumen = await ResumenAsync(sesion.CajaActual.Id);
            if (monto > resumen.EfectivoEsperado) return Resultado.Falla($"No hay suficiente efectivo en caja (S/ {resumen.EfectivoEsperado:N2}).");
        }
        await using var db = await factory.CreateDbContextAsync();
        db.MovimientosCaja.Add(new MovimientoCaja { CajaId = sesion.CajaActual.Id, Tipo = tipo, Monto = monto, Concepto = concepto.Trim() });
        await db.SaveChangesAsync();
        return Resultado.Ok(tipo == TipoMovimientoCaja.Ingreso ? "Ingreso registrado." : "Egreso registrado.");
    }

    public async Task<ResumenCaja> ResumenAsync(int cajaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var caja = await db.Cajas.AsNoTracking().FirstAsync(c => c.Id == cajaId);
        var pagos = await db.Ventas.AsNoTracking().Where(v => v.CajaId == cajaId && v.Estado == EstadoVenta.Emitida)
            .SelectMany(v => v.Pagos).ToListAsync();
        var movs = await db.MovimientosCaja.AsNoTracking().Where(m => m.CajaId == cajaId).ToListAsync();

        var efectivo = pagos.Where(p => p.Medio == MedioPago.Efectivo).Sum(p => p.Monto);
        var digitales = pagos.Where(p => p.Medio is not (MedioPago.Efectivo or MedioPago.Credito)).Sum(p => p.Monto);
        var credito = pagos.Where(p => p.Medio == MedioPago.Credito).Sum(p => p.Monto);
        var ingresos = movs.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso && m.Medio == MedioPago.Efectivo).Sum(m => m.Monto);
        var egresos = movs.Where(m => m.Tipo == TipoMovimientoCaja.Egreso && m.Medio == MedioPago.Efectivo).Sum(m => m.Monto);
        var abonos = movs.Where(m => m.Tipo == TipoMovimientoCaja.Ingreso && m.Medio == MedioPago.Efectivo && m.Concepto.StartsWith("Abono")).Sum(m => m.Monto);
        var esperado = CalculadoraPrecios.Redondear(caja.MontoInicial + efectivo + ingresos - egresos);
        return new ResumenCaja(caja.MontoInicial, efectivo, digitales, credito, ingresos, egresos, abonos, esperado);
    }

    public async Task<List<MovimientoCaja>> MovimientosAsync(int cajaId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.MovimientosCaja.AsNoTracking().Where(m => m.CajaId == cajaId).OrderByDescending(m => m.Fecha).ToListAsync();
    }

    public async Task<Resultado> CerrarAsync(decimal efectivoContado, string? observacion)
    {
        if (sesion.CajaActual is null) return Resultado.Falla("No hay caja abierta.");
        if (efectivoContado < 0) return Resultado.Falla("El monto contado no puede ser negativo.");
        var resumen = await ResumenAsync(sesion.CajaActual.Id);
        await using var db = await factory.CreateDbContextAsync();
        var caja = await db.Cajas.FirstAsync(c => c.Id == sesion.CajaActual.Id);
        caja.FechaCierre = DateTime.Now;
        caja.EfectivoEsperado = resumen.EfectivoEsperado;
        caja.EfectivoContado = efectivoContado;
        caja.Observacion = observacion;
        caja.Estado = EstadoCaja.Cerrada;
        await db.SaveChangesAsync();
        sesion.CajaActual = null;
        sesion.NotificarCajaCambiada();

        var diferencia = efectivoContado - resumen.EfectivoEsperado;
        var texto = diferencia switch
        {
            0 => "Caja cuadrada.",
            > 0 => $"Sobrante de S/ {diferencia:N2}.",
            _ => $"Faltante de S/ {Math.Abs(diferencia):N2}."
        };
        return Resultado.Ok($"Caja cerrada. {texto}");
    }

    public async Task<List<Caja>> HistorialAsync(int maximo = 30)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Cajas.AsNoTracking().Include(c => c.Usuario).OrderByDescending(c => c.FechaApertura).Take(maximo).ToListAsync();
    }
}
