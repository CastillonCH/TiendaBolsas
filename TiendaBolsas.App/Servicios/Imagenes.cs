using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TiendaBolsas.App.Servicios;

/// <summary>
/// Deja todas las fotos de productos iguales: cuadradas, centradas, con fondo blanco y orientación correcta.
/// Así se ven uniformes en el catálogo, el punto de venta y el PDF.
/// </summary>
public static class Imagenes
{
    public const int Lado = 800;
    private const double Margen = 0.06;

    public static string NormalizarProducto(string rutaOrigen)
    {
        var fuente = Cargar(rutaOrigen);
        var util = Lado * (1 - 2 * Margen);
        var escala = Math.Min(util / fuente.PixelWidth, util / fuente.PixelHeight);
        var ancho = fuente.PixelWidth * escala;
        var alto = fuente.PixelHeight * escala;

        var dibujo = new DrawingVisual();
        using (var dc = dibujo.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, Lado, Lado));
            dc.DrawImage(fuente, new Rect((Lado - ancho) / 2, (Lado - alto) / 2, ancho, alto));
        }
        var bmp = new RenderTargetBitmap(Lado, Lado, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dibujo);

        var destino = Path.Combine(Path.GetTempPath(), $"tb_foto_{Guid.NewGuid():N}.jpg");
        var enc = new JpegBitmapEncoder { QualityLevel = 90 };
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(destino);
        enc.Save(fs);
        return destino;
    }

    /// <summary>Carga la imagen girándola según la orientación EXIF (fotos tomadas con el celular).</summary>
    private static BitmapSource Cargar(string ruta)
    {
        using var fs = File.OpenRead(ruta);
        var frame = BitmapFrame.Create(fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource img = frame;
        if (img.PixelWidth > 2400 || img.PixelHeight > 2400)
        {
            var f = 2400.0 / Math.Max(img.PixelWidth, img.PixelHeight);
            img = new TransformedBitmap(img, new ScaleTransform(f, f));
        }

        var orientacion = 1;
        try
        {
            if (frame.Metadata is BitmapMetadata meta && meta.GetQuery("System.Photo.Orientation") is ushort o) orientacion = o;
        }
        catch { /* sin metadatos */ }

        Transform? giro = orientacion switch
        {
            3 => new RotateTransform(180),
            6 => new RotateTransform(90),
            8 => new RotateTransform(270),
            _ => null
        };
        if (giro is not null) img = new TransformedBitmap(img, giro);
        img.Freeze();
        return img;
    }
}
