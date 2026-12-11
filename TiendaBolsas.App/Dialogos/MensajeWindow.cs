using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TiendaBolsas.App.Ayudas;

namespace TiendaBolsas.App.Dialogos;

public enum TipoMensaje { Info, Error, Pregunta }

public class MensajeWindow : VentanaDialogo
{
    public MensajeWindow(string titulo, string mensaje, TipoMensaje tipo, string textoSi = "Aceptar", string? textoNo = null)
    {
        Title = titulo;
        var (icono, color, fondo) = tipo switch
        {
            TipoMensaje.Error => ("", "Peligro", "PeligroClaro"),
            TipoMensaje.Pregunta => ("", "Primario", "PrimarioClaro"),
            _ => ("", "Info", "InfoClaro")
        };

        var raiz = new StackPanel { Width = 400 };
        var fila = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
        var circulo = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = (Brush)FindResource(fondo),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 14, 0),
            Child = new TextBlock
            {
                Text = icono, FontFamily = (FontFamily)FindResource("Iconos"), FontSize = 20,
                Foreground = (Brush)FindResource(color), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        };
        fila.Children.Add(circulo);
        fila.Children.Add(new TextBlock { Text = mensaje, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = (Brush)FindResource("Texto"), VerticalAlignment = VerticalAlignment.Center });
        raiz.Children.Add(fila);

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (textoNo is not null)
        {
            var no = new Button { Content = textoNo, Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
            no.Click += (_, _) => DialogResult = false;
            botones.Children.Add(no);
        }
        var si = new Button { Content = textoSi, IsDefault = true, Style = (Style)FindResource(tipo == TipoMensaje.Error ? "BotonPrimario" : "BotonPrimario"), MinWidth = 90 };
        si.Click += (_, _) => DialogResult = true;
        botones.Children.Add(si);
        raiz.Children.Add(botones);
        Content = raiz;
        Loaded += (_, _) => si.Focus();
    }
}
