using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.Servicios;

/// <summary>Logo de la empresa: el que suba el dueño en Configuración o, si no hay, el logo por defecto.</summary>
public static class Logo
{
    private static readonly Uri PorDefecto = new("pack://application:,,,/Recursos/logo.png");

    public static string Ruta => App.Servicios.GetRequiredService<IRutasApp>().RutaLogo;
    public static bool EsPersonalizado => File.Exists(Ruta);

    public static ImageSource Obtener()
    {
        if (EsPersonalizado)
        {
            try
            {
                // Se lee en memoria para no bloquear el archivo (así se puede reemplazar después).
                var bmp = new BitmapImage();
                using var ms = new MemoryStream(File.ReadAllBytes(Ruta));
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 400;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { /* archivo dañado: se usa el de por defecto */ }
        }
        return new BitmapImage(PorDefecto);
    }

    /// <summary>Copia la imagen elegida como logo de la empresa (se guarda siempre como PNG).</summary>
    public static void Guardar(string rutaOrigen)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(rutaOrigen);
        bmp.EndInit();
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(Ruta);
        enc.Save(fs);
    }

    public static void Quitar()
    {
        if (File.Exists(Ruta)) File.Delete(Ruta);
    }
}
