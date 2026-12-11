using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Data;
using TiendaBolsas.Data.Servicios;
using TiendaBolsas.Sunat;

namespace TiendaBolsas.Tests;

/// <summary>Pruebas de integración contra SQLite en memoria con los datos de demostración.</summary>
public sealed class VentaServiceTests : IAsyncLifetime
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly Sesion _sesion = new();
    private IDbContextFactory<AppDbContext> _factory = null!;

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options;
        _factory = new FabricaPrueba(opciones);
        await DbInicializador.InicializarAsync(_factory);
        await using var db = await _factory.CreateDbContextAsync();
        _sesion.Iniciar(await db.Usuarios.FirstAsync(u => u.Login == "admin"));
        var caja = new CajaService(_factory, _sesion);
        await caja.AbrirAsync(50);
    }

    public Task DisposeAsync() => _conexion.DisposeAsync().AsTask();

    private VentaService Ventas() => new(_factory, _sesion, new FacturadorFactory(new ConfiguracionService(_factory)));

    [Fact]
    public async Task Venta_descuenta_stock_en_unidades_base_y_numera()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0001");
        var ciento = p.Presentaciones.First(x => x.Factor == 100);
        var stockAntes = p.StockUnidades;

        var r = await Ventas().RegistrarAsync(new VentaRequest(1, TipoComprobante.Boleta,
            [new ItemVentaRequest(p.Id, ciento.Id, 2, 3.50m, "Bolsa ciento")],
            [new PagoRequest(MedioPago.Efectivo, 10m)]));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal("B001-00000001", r.Valor!.NumeroCompleto);
        Assert.Equal(3m, r.Valor.Vuelto);
        await using var db2 = await _factory.CreateDbContextAsync();
        Assert.Equal(stockAntes - 200, (await db2.Productos.FindAsync(p.Id))!.StockUnidades);
    }

    [Fact]
    public async Task Venta_al_credito_aumenta_deuda_y_anulacion_la_revierte()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var cliente = await db.Clientes.FirstAsync(c => c.NumeroDocumento == "45678912");
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0002");
        var pres = p.Presentaciones.First(x => x.Factor == 1);

        var r = await Ventas().RegistrarAsync(new VentaRequest(cliente.Id, TipoComprobante.NotaVenta,
            [new ItemVentaRequest(p.Id, pres.Id, 100, 0.08m, "Bolsa")],
            [new PagoRequest(MedioPago.Credito, 8m)]));
        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(8m, (await new ClienteService(_factory, _sesion).ObtenerAsync(cliente.Id))!.SaldoDeuda);

        var anul = await Ventas().AnularAsync(r.Valor!.Id, "Error de digitación");
        Assert.True(anul.Exito, anul.Mensaje);
        Assert.Equal(0m, (await new ClienteService(_factory, _sesion).ObtenerAsync(cliente.Id))!.SaldoDeuda);
    }

    [Fact]
    public async Task No_vende_sin_stock()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0005");
        var pres = p.Presentaciones.First(x => x.Factor == 1);
        var r = await Ventas().RegistrarAsync(new VentaRequest(1, TipoComprobante.NotaVenta,
            [new ItemVentaRequest(p.Id, pres.Id, p.StockUnidades + 1, 0.2m, "x")],
            [new PagoRequest(MedioPago.Efectivo, 1000m)]));
        Assert.False(r.Exito);
    }

    [Fact]
    public async Task Facturacion_procesa_pendientes_en_modo_simulado()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0001");
        var pres = p.Presentaciones.First(x => x.Factor == 1);
        var r = await Ventas().RegistrarAsync(new VentaRequest(1, TipoComprobante.Boleta,
            [new ItemVentaRequest(p.Id, pres.Id, 10, 0.05m, "Bolsa")], [new PagoRequest(MedioPago.Yape, 0.5m)]));
        Assert.True(r.Exito, r.Mensaje);

        var fact = new FacturacionService(_factory, new FacturadorFactory(new ConfiguracionService(_factory)));
        Assert.Equal(1, await fact.ProcesarPendientesAsync());
        var venta = await Ventas().ObtenerAsync(r.Valor!.Id);
        Assert.Equal(EstadoComprobante.Aceptado, venta!.Comprobante!.Estado);
    }

    [Fact]
    public async Task Caja_calcula_efectivo_esperado()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0001");
        var pres = p.Presentaciones.First(x => x.Factor == 1000);
        await Ventas().RegistrarAsync(new VentaRequest(1, TipoComprobante.NotaVenta,
            [new ItemVentaRequest(p.Id, pres.Id, 1, 30m, "Millar")], [new PagoRequest(MedioPago.Efectivo, 50m)]));
        var caja = new CajaService(_factory, _sesion);
        await caja.RegistrarMovimientoAsync(TipoMovimientoCaja.Egreso, 5m, "Taxi");
        var resumen = await caja.ResumenAsync(_sesion.CajaActual!.Id);
        Assert.Equal(50m + 30m - 5m, resumen.EfectivoEsperado);
    }

    private sealed class FabricaPrueba(DbContextOptions<AppDbContext> opciones) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(opciones);
    }
}
