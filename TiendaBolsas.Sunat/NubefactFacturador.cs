using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Sunat;

/// <summary>
/// Cliente del API JSON de Nubefact (PSE/OSE). Nubefact genera el XML UBL 2.1, lo firma y lo envía a SUNAT.
/// La RUTA y el TOKEN se obtienen del panel de Nubefact (también ofrece un entorno de pruebas).
/// </summary>
public class NubefactFacturador(HttpClient http, string ruta, string token) : IFacturadorElectronico
{
    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public string Nombre => "Nubefact";

    public async Task<RespuestaEmision> EmitirAsync(DocumentoElectronico d, CancellationToken ct = default)
    {
        var cuerpo = new Dictionary<string, object?>
        {
            ["operacion"] = "generar_comprobante",
            ["tipo_de_comprobante"] = d.Tipo == TipoComprobante.Factura ? 1 : 2,
            ["serie"] = d.Serie,
            ["numero"] = d.Numero,
            ["sunat_transaction"] = 1,
            ["cliente_tipo_de_documento"] = d.ClienteTipoDocumento switch
            {
                TipoDocumentoIdentidad.Ruc => "6",
                TipoDocumentoIdentidad.Dni => "1",
                TipoDocumentoIdentidad.CarnetExtranjeria => "4",
                _ => "-"
            },
            ["cliente_numero_de_documento"] = string.IsNullOrWhiteSpace(d.ClienteNumeroDocumento) ? "-" : d.ClienteNumeroDocumento,
            ["cliente_denominacion"] = d.ClienteNombre,
            ["cliente_direccion"] = d.ClienteDireccion ?? "",
            ["fecha_de_emision"] = d.FechaEmision.ToString("dd-MM-yyyy"),
            ["moneda"] = 1,
            ["porcentaje_de_igv"] = d.AfectoIgv ? d.PorcentajeIgv : 0,
            ["total_gravada"] = d.AfectoIgv ? d.TotalGravada : null,
            ["total_exonerada"] = d.AfectoIgv ? null : d.TotalExonerada,
            ["total_igv"] = d.TotalIgv,
            ["total"] = d.Total,
            ["enviar_automaticamente_a_la_sunat"] = true,
            ["enviar_automaticamente_al_cliente"] = false,
            ["formato_de_pdf"] = "TICKET",
            ["items"] = d.Lineas.Select(l => new Dictionary<string, object?>
            {
                ["unidad_de_medida"] = "NIU",
                ["codigo"] = l.Codigo,
                ["descripcion"] = l.Descripcion,
                ["cantidad"] = l.Cantidad,
                ["valor_unitario"] = l.ValorUnitario,
                ["precio_unitario"] = l.PrecioUnitario,
                ["subtotal"] = l.Subtotal,
                ["tipo_de_igv"] = d.AfectoIgv ? 1 : 8, // 1 = gravado, 8 = exonerado
                ["igv"] = l.Igv,
                ["total"] = l.Total,
                ["anticipo_regularizacion"] = false
            }).ToList()
        };

        var json = await EnviarAsync(cuerpo, ct);
        if (json.TryGetProperty("errors", out var err))
            return new(EstadoComprobante.Rechazado, err.ToString());

        var aceptada = json.TryGetProperty("aceptada_por_sunat", out var a) && a.ValueKind == JsonValueKind.True;
        var descripcion = Texto(json, "sunat_description") ?? (aceptada ? "Aceptado" : "En proceso de envío a SUNAT");
        return new(aceptada ? EstadoComprobante.Aceptado : EstadoComprobante.Pendiente, descripcion,
            Texto(json, "codigo_hash"), Texto(json, "cadena_para_codigo_qr"), Texto(json, "enlace_del_pdf"));
    }

    public async Task<RespuestaEmision> AnularAsync(TipoComprobante tipo, string serie, int numero, string motivo, CancellationToken ct = default)
    {
        var cuerpo = new Dictionary<string, object?>
        {
            ["operacion"] = "generar_anulacion",
            ["tipo_de_comprobante"] = tipo == TipoComprobante.Factura ? 1 : 2,
            ["serie"] = serie,
            ["numero"] = numero,
            ["motivo"] = motivo,
            ["codigo_unico"] = ""
        };
        var json = await EnviarAsync(cuerpo, ct);
        if (json.TryGetProperty("errors", out var err))
            return new(EstadoComprobante.Error, err.ToString());
        return new(EstadoComprobante.Anulado, Texto(json, "sunat_description") ?? "Anulación enviada.");
    }

    private async Task<JsonElement> EnviarAsync(object cuerpo, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, ruta)
        {
            Content = JsonContent.Create(cuerpo, options: Json)
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Token", $"token=\"{token}\"");
        using var resp = await http.SendAsync(req, ct);
        var texto = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(texto) ? "{}" : texto);
        return doc.RootElement.Clone();
    }

    private static string? Texto(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
