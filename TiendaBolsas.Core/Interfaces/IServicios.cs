using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;

namespace TiendaBolsas.Core.Interfaces;

public interface ISesion
{
    Usuario? UsuarioActual { get; }
    Caja? CajaActual { get; set; }
    bool EsAdministrador { get; }
    void Iniciar(Usuario usuario);
    void Cerrar();
    event EventHandler? CajaCambiada;
    void NotificarCajaCambiada();
}

public interface IAuthService
{
    Task<Resultado<Usuario>> IniciarSesionAsync(string login, string password);
    Task<Resultado> CambiarPasswordAsync(int usuarioId, string actual, string nueva);
    /// <summary>Crea una clave de recuperación nueva (la anterior deja de servir). Devuelve la clave para mostrarla una sola vez.</summary>
    Task<Resultado<string>> GenerarClaveRecuperacionAsync(int usuarioId);
    /// <summary>Administrador que olvidó su contraseña: la cambia con su clave de recuperación y recibe una clave nueva.</summary>
    Task<Resultado<string>> RecuperarConClaveAsync(string login, string clave, string nuevaPassword);
    Task<bool> TieneClaveRecuperacionAsync(int usuarioId);
}

public interface IUsuarioService
{
    Task<List<Usuario>> ListarAsync();
    Task<bool> HayUsuariosAsync();
    Task<Resultado> GuardarAsync(Usuario usuario, string? nuevaPassword);
    /// <summary>Asigna una contraseña temporal que el usuario debe cambiar al ingresar. Devuelve la contraseña temporal.</summary>
    Task<Resultado<string>> RestablecerPasswordAsync(int usuarioId);
}

public interface ICategoriaService
{
    Task<List<Categoria>> ListarAsync();
    Task<Resultado> GuardarAsync(Categoria categoria);
    Task<Resultado> EliminarAsync(int id);
}

public interface IProductoService
{
    Task<List<Producto>> ListarAsync(string? filtro = null, int? categoriaId = null, bool soloActivos = true);
    Task<Producto?> ObtenerAsync(int id);
    Task<Producto?> BuscarPorCodigoAsync(string codigo);
    Task<Resultado<Producto>> GuardarAsync(Producto producto, string? rutaImagenNueva, bool quitarImagen);
    Task<Resultado> CambiarEstadoAsync(int id, bool activo);
    Task<string> SiguienteCodigoAsync();
    string? RutaImagen(string? nombreArchivo);
}

public interface IInventarioService
{
    Task<List<MovimientoStock>> KardexAsync(int productoId, int maximo = 200);
    Task<Resultado> AjustarAsync(int productoId, TipoMovimientoStock tipo, int unidades, string motivo);
    Task<List<Producto>> StockBajoAsync();
}

public interface IClienteService
{
    Task<List<Cliente>> ListarAsync(string? filtro = null, bool soloConDeuda = false);
    Task<Cliente?> ObtenerAsync(int id);
    Task<Cliente?> BuscarPorDocumentoAsync(string numero);
    Task<Resultado<Cliente>> GuardarAsync(Cliente cliente);
    Task<List<MovimientoCredito>> MovimientosAsync(int clienteId);
    Task<Resultado> RegistrarAbonoAsync(int clienteId, decimal monto, MedioPago medio, string? nota);
}

public interface IProveedorService
{
    Task<List<Proveedor>> ListarAsync();
    Task<Resultado> GuardarAsync(Proveedor proveedor);
}

public interface ICompraService
{
    Task<List<Compra>> ListarAsync(DateTime desde, DateTime hasta);
    Task<Resultado<Compra>> RegistrarAsync(CompraRequest request);
}

public interface IVentaService
{
    Task<Resultado<Venta>> RegistrarAsync(VentaRequest request);
    Task<Venta?> ObtenerAsync(int id);
    Task<List<Venta>> ListarAsync(DateTime desde, DateTime hasta, string? filtro = null);
    Task<Resultado> AnularAsync(int ventaId, string motivo);
}

public interface ICajaService
{
    Task<Caja?> CajaAbiertaAsync(int usuarioId);
    Task<Resultado<Caja>> AbrirAsync(decimal montoInicial);
    Task<Resultado> RegistrarMovimientoAsync(TipoMovimientoCaja tipo, decimal monto, string concepto);
    Task<ResumenCaja> ResumenAsync(int cajaId);
    Task<List<MovimientoCaja>> MovimientosAsync(int cajaId);
    Task<Resultado> CerrarAsync(decimal efectivoContado, string? observacion);
    Task<List<Caja>> HistorialAsync(int maximo = 30);
}

public interface IConfiguracionService
{
    Task<Configuracion> ObtenerAsync();
    Task<Resultado> GuardarAsync(Configuracion configuracion);
    Task<List<Serie>> SeriesAsync();
    Task<Resultado> GuardarSeriesAsync(IEnumerable<Serie> series);
    /// <summary>Cantidad de boletas y facturas emitidas en modo de prueba.</summary>
    Task<int> ComprobantesDePruebaAsync();
    /// <summary>
    /// Pasa a emisión real con el proveedor: aparta los comprobantes de prueba (su serie pasa a "P...")
    /// y reinicia la numeración de boletas y facturas para empezar en 1 ante SUNAT.
    /// </summary>
    Task<Resultado> IniciarEmisionRealAsync();
}

public interface IReporteService
{
    Task<ResumenDashboard> DashboardAsync();
    Task<ReporteVentas> VentasAsync(DateTime desde, DateTime hasta);
    Task<List<Venta>> UltimasVentasAsync(int cantidad = 8);
    Task<string> ExportarExcelAsync(DateTime desde, DateTime hasta, string rutaArchivo);
}

public interface ICatalogoPdfService
{
    Task<string> GenerarAsync(string rutaArchivo, int? categoriaId = null, bool mostrarPrecios = true);
}

public interface IFacturacionService
{
    /// <summary>Envía los comprobantes pendientes. Devuelve cuántos se procesaron.</summary>
    Task<int> ProcesarPendientesAsync(CancellationToken ct = default);
    Task<Resultado> ReenviarAsync(int ventaId);
}

public interface IBackupService
{
    Task<Resultado<string>> RealizarBackupAsync(string? carpetaDestino = null);
    Task RespaldoAutomaticoSiCorrespondeAsync();
    /// <summary>Reemplaza la base de datos por un respaldo (antes guarda una copia de la actual).</summary>
    Task<Resultado> RestaurarAsync(string rutaRespaldo);
}

/// <summary>Puerta hacia SUNAT (OSE / PSE). Cambiar de proveedor = cambiar de implementación.</summary>
public interface IFacturadorElectronico
{
    string Nombre { get; }
    /// <summary>True si no envía nada a SUNAT (modo de prueba).</summary>
    bool EsPrueba => false;
    Task<RespuestaEmision> EmitirAsync(DocumentoElectronico documento, CancellationToken ct = default);
    Task<RespuestaEmision> AnularAsync(TipoComprobante tipo, string serie, int numero, string motivo, CancellationToken ct = default);
}

public interface IFacturadorFactory
{
    Task<IFacturadorElectronico> CrearAsync();
}

public interface IRutasApp
{
    string CarpetaDatos { get; }
    string BaseDatos { get; }
    string CarpetaImagenes { get; }
    string CarpetaBackups { get; }
    string CarpetaDocumentos { get; }
    /// <summary>Logo de la empresa (opcional). Si el archivo no existe se usa el logo por defecto.</summary>
    string RutaLogo { get; }
}
