using TiendaBolsas.Core.Enums;

namespace TiendaBolsas.Core.Entidades;

public abstract class EntidadBase
{
    public int Id { get; set; }
}

public class Usuario : EntidadBase
{
    public string Nombre { get; set; } = "";
    public string Login { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public RolUsuario Rol { get; set; } = RolUsuario.Vendedor;
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.Now;
    /// <summary>Hash de la clave de recuperación (solo administradores).</summary>
    public string? ClaveRecuperacionHash { get; set; }
    /// <summary>Contraseña temporal asignada por el administrador: se pide cambiarla al ingresar.</summary>
    public bool DebeCambiarPassword { get; set; }
    public int IntentosFallidos { get; set; }
    public DateTime? BloqueadoHasta { get; set; }
}

public class Categoria : EntidadBase
{
    public string Nombre { get; set; } = "";
    /// <summary>Color en formato #RRGGBB usado en el catálogo.</summary>
    public string Color { get; set; } = "#14B8A6";
    public List<Producto> Productos { get; set; } = [];
    public override string ToString() => Nombre;
}

public class Producto : EntidadBase
{
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Descripcion { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public string? Medida { get; set; }
    public string? Color { get; set; }
    public string? Material { get; set; }
    public string? Grosor { get; set; }
    /// <summary>Nombre del archivo de imagen dentro de la carpeta de imágenes de la app.</summary>
    public string? Imagen { get; set; }
    /// <summary>Stock siempre en unidades base (1 bolsa = 1 unidad).</summary>
    public int StockUnidades { get; set; }
    public int StockMinimo { get; set; }
    /// <summary>Costo promedio por unidad base.</summary>
    public decimal CostoUnitario { get; set; }
    public bool Activo { get; set; } = true;
    public List<Presentacion> Presentaciones { get; set; } = [];

    public bool StockBajo => StockUnidades <= StockMinimo;
    public override string ToString() => Nombre;
}

/// <summary>Forma de venta: unidad, ciento, millar, paquete x50...</summary>
public class Presentacion : EntidadBase
{
    public int ProductoId { get; set; }
    public Producto? Producto { get; set; }
    public string Nombre { get; set; } = "Unidad";
    /// <summary>Cuántas unidades base contiene.</summary>
    public int Factor { get; set; } = 1;
    public decimal PrecioMenor { get; set; }
    public decimal PrecioMayor { get; set; }
    /// <summary>Desde esta cantidad (de la presentación) se aplica el precio por mayor. 0 = no aplica.</summary>
    public int CantidadMayor { get; set; }
    public string? CodigoBarras { get; set; }
    public override string ToString() => Factor == 1 ? Nombre : $"{Nombre} (x{Factor})";
}

public class MovimientoStock : EntidadBase
{
    public int ProductoId { get; set; }
    public Producto? Producto { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Now;
    public TipoMovimientoStock Tipo { get; set; }
    /// <summary>Positivo entra, negativo sale.</summary>
    public int Cantidad { get; set; }
    public int StockResultante { get; set; }
    public string? Referencia { get; set; }
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
}

public class Proveedor : EntidadBase
{
    public string RazonSocial { get; set; } = "";
    public string? Ruc { get; set; }
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public bool Activo { get; set; } = true;
    public override string ToString() => RazonSocial;
}

public class Compra : EntidadBase
{
    public int ProveedorId { get; set; }
    public Proveedor? Proveedor { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Now;
    public string? NumeroDocumento { get; set; }
    public decimal Total { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public List<DetalleCompra> Detalles { get; set; } = [];
}

public class DetalleCompra : EntidadBase
{
    public int CompraId { get; set; }
    public int ProductoId { get; set; }
    public Producto? Producto { get; set; }
    public int PresentacionId { get; set; }
    public int Cantidad { get; set; }
    public decimal CostoPresentacion { get; set; }
    public decimal Subtotal { get; set; }
    public int UnidadesBase { get; set; }
}

public class Cliente : EntidadBase
{
    public TipoDocumentoIdentidad TipoDocumento { get; set; } = TipoDocumentoIdentidad.Dni;
    public string? NumeroDocumento { get; set; }
    public string Nombre { get; set; } = "";
    public string? Direccion { get; set; }
    public string? Telefono { get; set; }
    public decimal LimiteCredito { get; set; }
    public decimal SaldoDeuda { get; set; }
    public bool Activo { get; set; } = true;
    public bool EsVarios => Id == ClienteVariosId;
    public const int ClienteVariosId = 1;
    public override string ToString() => string.IsNullOrWhiteSpace(NumeroDocumento) ? Nombre : $"{Nombre} - {NumeroDocumento}";
}

public class MovimientoCredito : EntidadBase
{
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Now;
    public TipoMovimientoCredito Tipo { get; set; }
    public decimal Monto { get; set; }
    public decimal SaldoResultante { get; set; }
    public int? VentaId { get; set; }
    public MedioPago? MedioAbono { get; set; }
    public string? Nota { get; set; }
    public int UsuarioId { get; set; }
}

public class Venta : EntidadBase
{
    public DateTime Fecha { get; set; } = DateTime.Now;
    public int ClienteId { get; set; }
    public Cliente? Cliente { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public int? CajaId { get; set; }
    public TipoComprobante TipoComprobante { get; set; }
    public string Serie { get; set; } = "";
    public int Numero { get; set; }
    public decimal OpGravada { get; set; }
    public decimal OpExonerada { get; set; }
    public decimal Igv { get; set; }
    public decimal Total { get; set; }
    public decimal Vuelto { get; set; }
    public EstadoVenta Estado { get; set; } = EstadoVenta.Emitida;
    public string? MotivoAnulacion { get; set; }
    public List<DetalleVenta> Detalles { get; set; } = [];
    public List<Pago> Pagos { get; set; } = [];
    public ComprobanteElectronico? Comprobante { get; set; }

    public string NumeroCompleto => $"{Serie}-{Numero:D8}";
}

public class DetalleVenta : EntidadBase
{
    public int VentaId { get; set; }
    public int ProductoId { get; set; }
    public Producto? Producto { get; set; }
    public int PresentacionId { get; set; }
    public string Descripcion { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
    public int UnidadesBase { get; set; }
    public decimal CostoUnitarioBase { get; set; }
}

public class Pago : EntidadBase
{
    public int VentaId { get; set; }
    public MedioPago Medio { get; set; }
    public decimal Monto { get; set; }
    public string? Referencia { get; set; }
}

public class ComprobanteElectronico : EntidadBase
{
    public int VentaId { get; set; }
    public Venta? Venta { get; set; }
    public EstadoComprobante Estado { get; set; } = EstadoComprobante.Pendiente;
    public int Intentos { get; set; }
    public string? Mensaje { get; set; }
    public string? Hash { get; set; }
    public string? CadenaQr { get; set; }
    public string? EnlacePdf { get; set; }
    public DateTime? FechaEnvio { get; set; }
    /// <summary>Emitido en modo de prueba: no se envió a SUNAT y no tiene valor tributario.</summary>
    public bool EsPrueba { get; set; }
}

public class Caja : EntidadBase
{
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime FechaApertura { get; set; } = DateTime.Now;
    public decimal MontoInicial { get; set; }
    public DateTime? FechaCierre { get; set; }
    public decimal? EfectivoContado { get; set; }
    public decimal? EfectivoEsperado { get; set; }
    public string? Observacion { get; set; }
    public EstadoCaja Estado { get; set; } = EstadoCaja.Abierta;
    public List<MovimientoCaja> Movimientos { get; set; } = [];
}

public class MovimientoCaja : EntidadBase
{
    public int CajaId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.Now;
    public TipoMovimientoCaja Tipo { get; set; }
    public MedioPago Medio { get; set; } = MedioPago.Efectivo;
    public string Concepto { get; set; } = "";
    public decimal Monto { get; set; }
    public int? VentaId { get; set; }
}

public class Serie : EntidadBase
{
    public TipoComprobante TipoComprobante { get; set; }
    public string Codigo { get; set; } = "";
    public int UltimoNumero { get; set; }
}

public class Configuracion : EntidadBase
{
    public string Ruc { get; set; } = "";
    public string RazonSocial { get; set; } = "";
    public string NombreComercial { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Yape { get; set; }
    public RegimenTributario Regimen { get; set; } = RegimenTributario.Mype;
    public decimal PorcentajeIgv { get; set; } = 18m;
    public ModoFacturacion ModoFacturacion { get; set; } = ModoFacturacion.Desactivada;
    public string? ApiUrl { get; set; }
    public string? ApiToken { get; set; }
    public string? Impresora { get; set; }
    public string PieTicket { get; set; } = "¡Gracias por su compra!";
    /// <summary>58 u 80 mm según la ticketera.</summary>
    public int AnchoTicketMm { get; set; } = 80;
    public string? CarpetaBackup { get; set; }
    public DateTime? UltimoBackup { get; set; }

    /// <summary>En el Nuevo RUS no se discrimina IGV ni se emiten facturas.</summary>
    public bool AfectoIgv => Regimen != RegimenTributario.NuevoRus;
    public bool PuedeEmitirFactura => Regimen != RegimenTributario.NuevoRus && EmiteElectronicos;
    /// <summary>Boletas y facturas solo con facturación en prueba o con proveedor configurado.</summary>
    public bool EmiteElectronicos => ModoFacturacion != ModoFacturacion.Desactivada;
}
