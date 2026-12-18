namespace TiendaBolsas.Core.Enums;

public enum RolUsuario { Administrador = 1, Vendedor = 2 }

public enum TipoComprobante { NotaVenta = 0, Factura = 1, Boleta = 2 }

public enum EstadoVenta { Emitida = 1, Anulada = 2 }

public enum EstadoComprobante { NoAplica = 0, Pendiente = 1, Aceptado = 2, Rechazado = 3, Error = 4, Anulado = 5 }

public enum MedioPago { Efectivo = 1, Yape = 2, Plin = 3, Tarjeta = 4, Transferencia = 5, Credito = 6 }

public enum TipoDocumentoIdentidad { SinDocumento = 0, Dni = 1, Ruc = 6, CarnetExtranjeria = 4 }

public enum TipoMovimientoStock { Entrada = 1, Venta = 2, AjustePositivo = 3, AjusteNegativo = 4, Merma = 5, AnulacionVenta = 6, StockInicial = 7 }

public enum TipoMovimientoCredito { Cargo = 1, Abono = 2 }

public enum TipoMovimientoCaja { Ingreso = 1, Egreso = 2 }

public enum EstadoCaja { Abierta = 1, Cerrada = 2 }

public enum RegimenTributario { General = 1, Mype = 2, Especial = 3, NuevoRus = 4 }

/// <summary>
/// Desactivada: solo notas de venta (uso real sin proveedor contratado).
/// Simulado: modo de prueba, los comprobantes no se envían a SUNAT y se imprimen como PRUEBA.
/// Nubefact: emisión real a través del OSE/PSE.
/// </summary>
public enum ModoFacturacion { Simulado = 0, Nubefact = 1, Desactivada = 2 }
