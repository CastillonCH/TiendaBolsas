using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.Convertidores;

/// <summary>Nombre de archivo → imagen (sin bloquear el archivo, con miniatura).</summary>
public class ImagenProductoConverter : IValueConverter
{
    private static readonly Dictionary<string, BitmapImage> Cache = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string nombre || string.IsNullOrWhiteSpace(nombre)) return null;
        var rutas = App.Servicios.GetRequiredService<IRutasApp>();
        var ruta = Path.Combine(rutas.CarpetaImagenes, nombre);
        return Cargar(ruta, parameter is string s && int.TryParse(s, out var w) ? w : 360);
    }

    public static BitmapImage? Cargar(string ruta, int ancho = 360)
    {
        if (!File.Exists(ruta)) return null;
        var clave = $"{ruta}|{ancho}";
        if (Cache.TryGetValue(clave, out var img)) return img;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.DecodePixelWidth = ancho;
            bmp.UriSource = new Uri(ruta);
            bmp.EndInit();
            bmp.Freeze();
            Cache[clave] = bmp;
            return bmp;
        }
        catch { return null; }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class HexABrushConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value as string ?? "#14B8A6")); }
        catch { return Brushes.Teal; }
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class Iniciales : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var palabras = (value as string ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => char.IsLetter(p[0])).Take(2).Select(p => char.ToUpper(p[0]));
        return string.Concat(palabras);
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible si el valor es "verdadero" (bool true, número &gt; 0, texto no vacío, objeto no nulo). Parámetro "inv" invierte.</summary>
public class VisibleSiConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var v = value switch
        {
            null => false,
            bool b => b,
            int i => i > 0,
            decimal d => d > 0,
            double d => d > 0,
            string s => !string.IsNullOrWhiteSpace(s),
            System.Collections.ICollection c => c.Count > 0,
            _ => true
        };
        if (parameter as string == "inv") v = !v;
        return v ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class InvertirBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Para RadioButtons enlazados a un enum: IsChecked="{Binding Prop, Converter=..., ConverterParameter=Valor}".</summary>
public class EnumABoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString() == parameter?.ToString();

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string s ? Enum.Parse(targetType, s) : Binding.DoNothing;
}

public class EstadoComprobanteFondoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var clave = value switch
        {
            EstadoComprobante.Aceptado => "ExitoClaro",
            EstadoComprobante.Pendiente => "AdvertenciaClaro",
            EstadoComprobante.Rechazado or EstadoComprobante.Error => "PeligroClaro",
            EstadoComprobante.Anulado => "Fondo",
            EstadoVenta.Anulada => "PeligroClaro",
            EstadoVenta.Emitida => "ExitoClaro",
            _ => "Fondo"
        };
        return Application.Current.FindResource(clave);
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class EstadoComprobanteTextoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var clave = value switch
        {
            EstadoComprobante.Aceptado => "Exito",
            EstadoComprobante.Pendiente => "Advertencia",
            EstadoComprobante.Rechazado or EstadoComprobante.Error => "Peligro",
            EstadoVenta.Anulada => "Peligro",
            EstadoVenta.Emitida => "Exito",
            _ => "TextoSecundario"
        };
        return Application.Current.FindResource(clave);
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Texto amigable para enums.</summary>
public class EnumTextoConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        null => "",
        TipoComprobante.NotaVenta => "Nota de venta",
        TipoComprobante t => t.ToString(),
        EstadoComprobante.NoAplica => "—",
        MedioPago.Credito => "Crédito",
        TipoDocumentoIdentidad.Dni => "DNI",
        TipoDocumentoIdentidad.Ruc => "RUC",
        TipoDocumentoIdentidad.SinDocumento => "Sin documento",
        TipoDocumentoIdentidad.CarnetExtranjeria => "Carné de extranjería",
        TipoMovimientoStock.AjustePositivo => "Ajuste (+)",
        TipoMovimientoStock.AjusteNegativo => "Ajuste (−)",
        TipoMovimientoStock.AnulacionVenta => "Anulación",
        TipoMovimientoStock.StockInicial => "Stock inicial",
        RegimenTributario.NuevoRus => "Nuevo RUS",
        RegimenTributario.Mype => "MYPE Tributario",
        RegimenTributario.Especial => "Régimen Especial (RER)",
        RegimenTributario.General => "Régimen General",
        RolUsuario.Administrador => "Administrador",
        ModoFacturacion.Simulado => "Modo de prueba (sin SUNAT)",
        ModoFacturacion.Nubefact => "Emisión real con Nubefact",
        ModoFacturacion.Desactivada => "Solo notas de venta",
        _ => value.ToString() ?? ""
    };
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Monto → ancho proporcional (para barras simples). Parámetro: ancho máximo.</summary>
public class AnchoBarraConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not decimal v || values[1] is not decimal max || max <= 0) return 4.0;
        var ancho = double.TryParse(parameter as string, NumberStyles.Any, CultureInfo.InvariantCulture, out var w) ? w : 300;
        return Math.Max(4, (double)(v / max) * ancho);
    }
    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Ruta completa → imagen (para vistas previas de archivos elegidos).</summary>
public class RutaImagenConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string ruta && !string.IsNullOrWhiteSpace(ruta) ? ImagenProductoConverter.Cargar(ruta, 600) : null;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>true si ninguno de los valores es true (ej. habilitar un botón si no está ocupado ni bloqueado).</summary>
public class NingunoVerdaderoConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) => !values.Any(v => v is true);
    public object[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
