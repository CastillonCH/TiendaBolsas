using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

public class ClienteService(IDbContextFactory<AppDbContext> factory, Sesion sesion) : IClienteService
{
    public async Task<List<Cliente>> ListarAsync(string? filtro = null, bool soloConDeuda = false)
    {
        await using var db = await factory.CreateDbContextAsync();
        var q = db.Clientes.AsNoTracking().Where(c => c.Activo);
        if (soloConDeuda) q = q.Where(c => c.SaldoDeuda > 0);
        if (!string.IsNullOrWhiteSpace(filtro))
        {
            var f = filtro.Trim().ToLower();
            q = q.Where(c => c.Nombre.ToLower().Contains(f) || (c.NumeroDocumento != null && c.NumeroDocumento.Contains(f)));
        }
        return await q.OrderBy(c => c.Id == Cliente.ClienteVariosId ? 0 : 1).ThenBy(c => c.Nombre).ToListAsync();
    }

    public async Task<Cliente?> ObtenerAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task<Cliente?> BuscarPorDocumentoAsync(string numero)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Clientes.AsNoTracking().FirstOrDefaultAsync(c => c.NumeroDocumento == numero.Trim());
    }

    public async Task<Resultado<Cliente>> GuardarAsync(Cliente c)
    {
        if (string.IsNullOrWhiteSpace(c.Nombre)) return Resultado<Cliente>.Falla("El nombre es obligatorio.");
        c.NumeroDocumento = string.IsNullOrWhiteSpace(c.NumeroDocumento) ? null : c.NumeroDocumento.Trim();
        switch (c.TipoDocumento)
        {
            case TipoDocumentoIdentidad.Dni when !ValidadorDocumento.EsDniValido(c.NumeroDocumento):
                return Resultado<Cliente>.Falla("El DNI debe tener 8 dígitos.");
            case TipoDocumentoIdentidad.Ruc when !ValidadorDocumento.EsRucValido(c.NumeroDocumento):
                return Resultado<Cliente>.Falla("El RUC no es válido (11 dígitos y dígito verificador).");
            case TipoDocumentoIdentidad.SinDocumento:
                c.NumeroDocumento = null;
                break;
        }
        if (c.LimiteCredito < 0) return Resultado<Cliente>.Falla("El límite de crédito no puede ser negativo.");

        await using var db = await factory.CreateDbContextAsync();
        if (c.NumeroDocumento is not null && await db.Clientes.AnyAsync(x => x.NumeroDocumento == c.NumeroDocumento && x.Id != c.Id))
            return Resultado<Cliente>.Falla("Ya existe un cliente con ese documento.");

        if (c.Id == 0) db.Clientes.Add(c);
        else
        {
            var e = await db.Clientes.FindAsync(c.Id);
            if (e is null) return Resultado<Cliente>.Falla("Cliente no encontrado.");
            if (e.Id == Cliente.ClienteVariosId) return Resultado<Cliente>.Falla("El cliente 'Varios' no se puede modificar.");
            e.TipoDocumento = c.TipoDocumento;
            e.NumeroDocumento = c.NumeroDocumento;
            e.Nombre = c.Nombre.Trim();
            e.Direccion = c.Direccion;
            e.Telefono = c.Telefono;
            e.LimiteCredito = c.LimiteCredito;
            e.Activo = c.Activo;
            c = e;
        }
        await db.SaveChangesAsync();
        return Resultado<Cliente>.Ok(c, "Cliente guardado.");
    }

    public async Task<List<MovimientoCredito>> MovimientosAsync(int clienteId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.MovimientosCredito.AsNoTracking().Where(m => m.ClienteId == clienteId)
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id).ToListAsync();
    }

    public async Task<Resultado> RegistrarAbonoAsync(int clienteId, decimal monto, MedioPago medio, string? nota)
    {
        if (monto <= 0) return Resultado.Falla("El monto debe ser mayor a cero.");
        if (medio == MedioPago.Credito) return Resultado.Falla("Medio de pago no válido para un abono.");
        await using var db = await factory.CreateDbContextAsync();
        var c = await db.Clientes.FindAsync(clienteId);
        if (c is null) return Resultado.Falla("Cliente no encontrado.");
        if (monto > c.SaldoDeuda + 0.001m) return Resultado.Falla($"El abono supera la deuda (S/ {c.SaldoDeuda:N2}).");

        await using var tx = await db.Database.BeginTransactionAsync();
        c.SaldoDeuda = CalculadoraPrecios.Redondear(c.SaldoDeuda - monto);
        db.MovimientosCredito.Add(new MovimientoCredito
        {
            ClienteId = c.Id, Tipo = TipoMovimientoCredito.Abono, Monto = monto, SaldoResultante = c.SaldoDeuda,
            MedioAbono = medio, Nota = nota, UsuarioId = sesion.UsuarioIdRequerido
        });
        if (sesion.CajaActual is not null)
            db.MovimientosCaja.Add(new MovimientoCaja
            {
                CajaId = sesion.CajaActual.Id, Tipo = TipoMovimientoCaja.Ingreso, Medio = medio, Monto = monto,
                Concepto = $"Abono de {c.Nombre}"
            });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Resultado.Ok($"Abono registrado. Saldo pendiente: S/ {c.SaldoDeuda:N2}");
    }
}
