using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data;

public class RutasApp : IRutasApp
{
    public RutasApp(string? carpetaBase = null)
    {
        CarpetaDatos = carpetaBase ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TiendaBolsas");
        Directory.CreateDirectory(CarpetaDatos);
        Directory.CreateDirectory(CarpetaImagenes);
        Directory.CreateDirectory(CarpetaBackups);
        Directory.CreateDirectory(CarpetaDocumentos);
    }

    public string CarpetaDatos { get; }
    public string BaseDatos => Path.Combine(CarpetaDatos, "tienda.db");
    public string CarpetaImagenes => Path.Combine(CarpetaDatos, "imagenes");
    public string CarpetaBackups => Path.Combine(CarpetaDatos, "backups");
    public string CarpetaDocumentos => Path.Combine(CarpetaDatos, "documentos");
    public string RutaLogo => Path.Combine(CarpetaDatos, "logo.png");
}
