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
            ModoFacturacion.Nubefact when !string.IsNullOrWhiteSpace(c.ApiUrl) && !string.IsNullOrWhiteSpace(c.ApiToken)
                => new NubefactFacturador(Http, c.ApiUrl, c.ApiToken),
            _ => new FacturadorSimulado()
        };
    }
}
