using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Reglas;
using TiendaBolsas.Data;
using TiendaBolsas.Data.Servicios;
using TiendaBolsas.Sunat;

namespace TiendaBolsas.Tests;

/// <summary>Recuperación de cuentas, bloqueo y modos de facturación (prueba, desactivada y real).</summary>
public sealed class SeguridadYFacturacionTests : IAsyncLifetime
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly Sesion _sesion = new();
    private IDbContextFactory<AppDbContext> _factory = null!;

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        _factory = new FabricaPrueba(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conexion).Options);
        await DbInicializador.InicializarAsync(_factory);
        await using var db = await _factory.CreateDbContextAsync();
        _sesion.Iniciar(await db.Usuarios.FirstAsync(u => u.Login == "admin"));
        await new CajaService(_factory, _sesion).AbrirAsync(50);
    }

    public Task DisposeAsync() => _conexion.DisposeAsync().AsTask();

    private AuthService Auth() => new(_factory);
    private ConfiguracionService Config() => new(_factory);
    private VentaService Ventas() => new(_factory, _sesion, new FacturadorFactory(Config()));
    private FacturacionService Facturacion() => new(_factory, new FacturadorFactory(Config()));

    private async Task<Resultado<Venta>> VenderAsync(TipoComprobante tipo)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var p = await db.Productos.Include(x => x.Presentaciones).FirstAsync(x => x.Codigo == "P0001");
        var pres = p.Presentaciones.First(x => x.Factor == 1);
        return await Ventas().RegistrarAsync(new VentaRequest(1, tipo,
            [new ItemVentaRequest(p.Id, pres.Id, 10, 0.05m, "Bolsa")], [new PagoRequest(MedioPago.Efectivo, 0.5m)]));
    }

    private async Task CambiarModoAsync(ModoFacturacion modo, string? url = null, string? token = null)
    {
        await using var db = await _factory.CreateDbContextAsync();
        var c = await db.Configuraciones.FirstAsync();
        c.ModoFacturacion = modo;
        c.Ruc = "20100070970";
        c.ApiUrl = url;
        c.ApiToken = token;
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Clave_de_recuperacion_permite_cambiar_la_contrasena_una_sola_vez()
    {
        var admin = _sesion.UsuarioActual!;
        var clave = (await Auth().GenerarClaveRecuperacionAsync(admin.Id)).Valor!;

        var r = await Auth().RecuperarConClaveAsync("ADMIN", clave.ToLower().Replace("-", " "), "nuevaClave99");

        Assert.True(r.Exito, r.Mensaje);
        Assert.NotEqual(clave, r.Valor);
        Assert.True((await Auth().IniciarSesionAsync("admin", "nuevaClave99")).Exito);
        Assert.False((await Auth().RecuperarConClaveAsync("admin", clave, "otraClave99")).Exito);
    }

    [Fact]
    public async Task Vendedor_no_tiene_clave_y_el_admin_le_asigna_temporal()
    {
        await using var db = await _factory.CreateDbContextAsync();
        var vendedor = await db.Usuarios.FirstAsync(u => u.Login == "vendedor");

        Assert.False((await Auth().GenerarClaveRecuperacionAsync(vendedor.Id)).Exito);
        var temporal = await new UsuarioService(_factory).RestablecerPasswordAsync(vendedor.Id);
        var login = await Auth().IniciarSesionAsync("vendedor", temporal.Valor!);

        Assert.Null(PasswordHasher.ValidarPolitica(temporal.Valor));
        Assert.True(login.Exito);
        Assert.True(login.Valor!.DebeCambiarPassword);
        Assert.True((await Auth().CambiarPasswordAsync(vendedor.Id, temporal.Valor!, "propia2026")).Exito);
        Assert.False((await Auth().IniciarSesionAsync("vendedor", "propia2026")).Valor!.DebeCambiarPassword);
    }

    [Fact]
    public async Task Bloqueo_tras_cinco_intentos_se_guarda_en_la_base()
    {
        for (var i = 0; i < 5; i++) await Auth().IniciarSesionAsync("admin", "incorrecta1");

        var r = await Auth().IniciarSesionAsync("admin", "admin123");

        Assert.False(r.Exito);
        Assert.Contains("Espera", r.Mensaje);
    }

    [Fact]
    public async Task Sin_facturacion_solo_se_emiten_notas_de_venta()
    {
        await CambiarModoAsync(ModoFacturacion.Desactivada);

        Assert.False((await VenderAsync(TipoComprobante.Boleta)).Exito);
        Assert.True((await VenderAsync(TipoComprobante.NotaVenta)).Exito);
    }

    [Fact]
    public async Task Modo_prueba_marca_el_comprobante_como_prueba()
    {
        var r = await VenderAsync(TipoComprobante.Boleta);
        await Facturacion().ProcesarPendientesAsync();

        var venta = await Ventas().ObtenerAsync(r.Valor!.Id);
        Assert.True(venta!.Comprobante!.EsPrueba);
    }

    [Fact]
    public async Task Modo_real_sin_token_no_simula_aceptacion()
    {
        var r = await VenderAsync(TipoComprobante.Boleta);
        await CambiarModoAsync(ModoFacturacion.Nubefact);

        await Facturacion().ProcesarPendientesAsync();

        var venta = await Ventas().ObtenerAsync(r.Valor!.Id);
        Assert.Equal(EstadoComprobante.Pendiente, venta!.Comprobante!.Estado);
        Assert.False(venta.Comprobante.EsPrueba);
    }

    [Fact]
    public async Task Activar_emision_real_aparta_pruebas_y_reinicia_numeracion()
    {
        var prueba = await VenderAsync(TipoComprobante.Boleta);
        await Facturacion().ProcesarPendientesAsync();
        await CambiarModoAsync(ModoFacturacion.Simulado, "https://api.nubefact.com/api/v1/demo", "token-demo");

        var r = await Config().IniciarEmisionRealAsync();

        Assert.True(r.Exito, r.Mensaje);
        var apartada = await Ventas().ObtenerAsync(prueba.Valor!.Id);
        Assert.Equal("PB001", apartada!.Serie);
        Assert.Equal(0, (await Config().SeriesAsync()).First(s => s.TipoComprobante == TipoComprobante.Boleta).UltimoNumero);
        Assert.Equal(ModoFacturacion.Nubefact, (await Config().ObtenerAsync()).ModoFacturacion);
        var real = await VenderAsync(TipoComprobante.Boleta);
        Assert.Equal(1, real.Valor!.Numero);
    }

    [Fact]
    public async Task No_se_pasa_a_modo_real_desde_la_lista_sin_el_boton()
    {
        var c = await Config().ObtenerAsync();
        c.ModoFacturacion = ModoFacturacion.Nubefact;

        Assert.False((await Config().GuardarAsync(c)).Exito);
    }

    [Theory]
    [InlineData("abcd-efgh-jkmn-pqrs", "ABCDEFGHJKMNPQRS")]
    [InlineData(" ab cd ", "ABCD")]
    public void Clave_se_normaliza(string entrada, string esperado) => Assert.Equal(esperado, Claves.Normalizar(entrada));

    private sealed class FabricaPrueba(DbContextOptions<AppDbContext> opciones) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => new(opciones);
    }
}
