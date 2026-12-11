using TiendaBolsas.Core.Enums;

namespace TiendaBolsas.Core.Dtos;

public record Resultado(bool Exito, string Mensaje)
{
    public static Resultado Ok(string mensaje = "Operación realizada.") => new(true, mensaje);
    public static Resultado Falla(string mensaje) => new(false, mensaje);
}

public record Resultado<T>(bool Exito, string Mensaje, T? Valor)
{
    public static Resultado<T> Ok(T valor, string mensaje = "Operación realizada.") => new(true, mensaje, valor);
    public static Resultado<T> Falla(string mensaje) => new(false, mensaje, default);
}

public record ItemVentaRequest(int ProductoId, int PresentacionId, decimal Cantidad, decimal PrecioUnitario, string Descripcion);

public record PagoRequest(MedioPago Medio, decimal Monto, string? Referencia = null);

public record VentaRequest(
    int ClienteId,
    TipoComprobante TipoComprobante,
    IReadOnlyList<ItemVentaRequest> Items,
    IReadOnlyList<PagoRequest> Pagos);

public record ItemCompraRequest(int ProductoId, int PresentacionId, int Cantidad, decimal CostoPresentacion);

public record CompraRequest(int ProveedorId, string? NumeroDocumento, DateTime Fecha, IReadOnlyList<ItemCompraRequest> Items);

public record ResumenDashboard(
    decimal VentasHoy,
    int CantidadVentasHoy,
    decimal VentasMes,
    int ProductosStockBajo,
    decimal DeudaPorCobrar,
    int ComprobantesPendientes,
    decimal UtilidadHoy);

public record VentaDiaria(DateTime Dia, int Cantidad, decimal Total);

public record ProductoTop(string Producto, int Unidades, decimal Total);

public record VentaPorMedio(MedioPago Medio, decimal Total);

public record ReporteVentas(
    DateTime Desde,
    DateTime Hasta,
    decimal Total,
    decimal Costo,
    decimal Utilidad,
    int CantidadVentas,
    decimal TicketPromedio,
    IReadOnlyList<VentaDiaria> PorDia,
    IReadOnlyList<ProductoTop> TopProductos,
    IReadOnlyList<VentaPorMedio> PorMedio);

public record ResumenCaja(
    decimal MontoInicial,
    decimal VentasEfectivo,
    decimal VentasDigitales,
    decimal VentasCredito,
    decimal Ingresos,
    decimal Egresos,
    decimal AbonosEfectivo,
    decimal EfectivoEsperado);

// ---- Facturación electrónica ----

public record LineaDocumentoElectronico(
    string Codigo,
    string Descripcion,
    decimal Cantidad,
    decimal ValorUnitario,
    decimal PrecioUnitario,
    decimal Subtotal,
    decimal Igv,
    decimal Total);

public record DocumentoElectronico(
    TipoComprobante Tipo,
    string Serie,
    int Numero,
    DateTime FechaEmision,
    TipoDocumentoIdentidad ClienteTipoDocumento,
    string ClienteNumeroDocumento,
    string ClienteNombre,
    string? ClienteDireccion,
    bool AfectoIgv,
    decimal PorcentajeIgv,
    decimal TotalGravada,
    decimal TotalExonerada,
    decimal TotalIgv,
    decimal Total,
    IReadOnlyList<LineaDocumentoElectronico> Lineas);

public record RespuestaEmision(
    EstadoComprobante Estado,
    string Mensaje,
    string? Hash = null,
    string? CadenaQr = null,
    string? EnlacePdf = null);
