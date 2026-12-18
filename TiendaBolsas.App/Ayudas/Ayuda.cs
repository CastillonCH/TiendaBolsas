using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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

    /// <summary>Cuadro numérico: solo acepta números y la coma se convierte en punto (3,50 → 3.50).</summary>
    public static readonly DependencyProperty NumericoProperty =
        DependencyProperty.RegisterAttached("Numerico", typeof(bool), typeof(Ayuda), new PropertyMetadata(false, AlCambiarNumerico));
    public static bool GetNumerico(DependencyObject o) => (bool)o.GetValue(NumericoProperty);
    public static void SetNumerico(DependencyObject o, bool v) => o.SetValue(NumericoProperty, v);

    private static void AlCambiarNumerico(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox tb) return;
        tb.PreviewTextInput -= FiltrarNumero;
        DataObject.RemovePastingHandler(tb, PegarNumero);
        tb.GotKeyboardFocus -= SeleccionarTodo;
        if (e.NewValue is not true) return;
        tb.PreviewTextInput += FiltrarNumero;
        DataObject.AddPastingHandler(tb, PegarNumero);
        tb.GotKeyboardFocus += SeleccionarTodo;
        tb.HorizontalContentAlignment = HorizontalAlignment.Right;
    }

    private static void FiltrarNumero(object sender, TextCompositionEventArgs e)
    {
        var tb = (TextBox)sender;
        if (e.Text == ",")
        {
            e.Handled = true;
            if (!tb.Text.Contains('.')) InsertarTexto(tb, ".");
            return;
        }
        e.Handled = !e.Text.All(c => char.IsDigit(c) || c == '.') || (e.Text == "." && tb.Text.Contains('.') && !tb.SelectedText.Contains('.'));
    }

    private static void PegarNumero(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(typeof(string)) is not string texto) { e.CancelCommand(); return; }
        texto = texto.Trim().Replace(',', '.');
        if (!decimal.TryParse(texto, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _)) { e.CancelCommand(); return; }
        var datos = new DataObject();
        datos.SetData(DataFormats.Text, texto);
        e.DataObject = datos;
    }

    private static void InsertarTexto(TextBox tb, string texto)
    {
        var inicio = tb.SelectionStart;
        tb.Text = tb.Text.Remove(inicio, tb.SelectionLength).Insert(inicio, texto);
        tb.CaretIndex = inicio + texto.Length;
    }

    private static void SeleccionarTodo(object sender, KeyboardFocusChangedEventArgs e) =>
        ((TextBox)sender).Dispatcher.BeginInvoke(((TextBox)sender).SelectAll);
}
