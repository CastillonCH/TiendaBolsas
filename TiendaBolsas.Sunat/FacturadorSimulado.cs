using System.Security.Cryptography;
using System.Text;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Sunat;

/// <summary>
/// Modo demostración / pruebas: simula la respuesta del OSE sin conexión.
/// Útil para presentar el proyecto y para pruebas unitarias.
/// </summary>
public class FacturadorSimulado : IFacturadorElectronico
{
    public string Nombre => "Simulado (pruebas)";

    public async Task<RespuestaEmision> EmitirAsync(DocumentoElectronico d, CancellationToken ct = default)
    {
        await Task.Delay(300, ct);
        if (d.Lineas.Count == 0) return new(EstadoComprobante.Rechazado, "El comprobante no tiene ítems.");
        if (d.Tipo == TipoComprobante.Factura && d.ClienteTipoDocumento != TipoDocumentoIdentidad.Ruc)
            return new(EstadoComprobante.Rechazado, "2800 - La factura requiere RUC del adquiriente.");

        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes($"{d.Serie}-{d.Numero}-{d.Total}")))[..28];
        return new(EstadoComprobante.Aceptado,
            $"[SIMULADO] La {(d.Tipo == TipoComprobante.Factura ? "Factura" : "Boleta")} {d.Serie}-{d.Numero} ha sido aceptada.",
            hash);
    }

    public async Task<RespuestaEmision> AnularAsync(TipoComprobante tipo, string serie, int numero, string motivo, CancellationToken ct = default)
    {
        await Task.Delay(200, ct);
        return new(EstadoComprobante.Anulado, $"[SIMULADO] Comunicación de baja de {serie}-{numero} aceptada.");
    }
}
