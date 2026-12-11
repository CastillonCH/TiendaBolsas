using System.Windows;

namespace TiendaBolsas.App.Ayudas;

/// <summary>Propiedades adjuntas usadas por los estilos (placeholder, ícono, radio).</summary>
public static class Ayuda
{
    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.RegisterAttached("Placeholder", typeof(string), typeof(Ayuda), new PropertyMetadata(""));
    public static string GetPlaceholder(DependencyObject o) => (string)o.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(DependencyObject o, string v) => o.SetValue(PlaceholderProperty, v);

    public static readonly DependencyProperty IconoProperty =
        DependencyProperty.RegisterAttached("Icono", typeof(string), typeof(Ayuda), new PropertyMetadata(""));
    public static string GetIcono(DependencyObject o) => (string)o.GetValue(IconoProperty);
    public static void SetIcono(DependencyObject o, string v) => o.SetValue(IconoProperty, v);

    public static readonly DependencyProperty RadioProperty =
        DependencyProperty.RegisterAttached("Radio", typeof(CornerRadius), typeof(Ayuda), new PropertyMetadata(new CornerRadius(8)));
    public static CornerRadius GetRadio(DependencyObject o) => (CornerRadius)o.GetValue(RadioProperty);
    public static void SetRadio(DependencyObject o, CornerRadius v) => o.SetValue(RadioProperty, v);
}
