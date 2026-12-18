using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Sunat;

/// <summary>Elige la implementación según la configuración (patrón Factory + Strategy).</summary>
public class FacturadorFactory(IConfiguracionService configuracion) : IFacturadorFactory
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public async Task<IFacturadorElectronico> CrearAsync()
    {
        var c = await configuracion.ObtenerAsync();
        return c.ModoFacturacion switch
        {
            ModoFacturacion.Simulado => new FacturadorSimulado(),
            ModoFacturacion.Nubefact when !string.IsNullOrWhiteSpace(c.ApiUrl) && !string.IsNullOrWhiteSpace(c.ApiToken)
                => new NubefactFacturador(Http, c.ApiUrl.Trim(), c.ApiToken.Trim()),
            // Nunca se simula una aceptación si se esperaba un envío real: el comprobante queda pendiente.
            _ => new FacturadorNoConfigurado()
        };
    }
}

/// <summary>Sin proveedor configurado: deja los comprobantes pendientes hasta completar la RUTA y el TOKEN.</summary>
public class FacturadorNoConfigurado : IFacturadorElectronico
{
    public string Nombre => "Sin proveedor configurado";

    public Task<RespuestaEmision> EmitirAsync(DocumentoElectronico d, CancellationToken ct = default) =>
        Task.FromResult(new RespuestaEmision(EstadoComprobante.Pendiente,
            "Falta configurar el proveedor de facturación (RUTA y TOKEN). El comprobante se enviará cuando esté configurado."));

    public Task<RespuestaEmision> AnularAsync(TipoComprobante tipo, string serie, int numero, string motivo, CancellationToken ct = default) =>
        Task.FromResult(new RespuestaEmision(EstadoComprobante.Error, "Falta configurar el proveedor de facturación."));
}
