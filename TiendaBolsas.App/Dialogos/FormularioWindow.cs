using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TiendaBolsas.App.Ayudas;

namespace TiendaBolsas.App.Dialogos;

public enum TipoCampo { Texto, TextoLargo, Monto, Entero, Password, Opciones, Check }

/// <summary>Definición de un campo para el formulario genérico.</summary>
public class Campo(string clave, string etiqueta, TipoCampo tipo = TipoCampo.Texto)
{
    public string Clave { get; } = clave;
    public string Etiqueta { get; } = etiqueta;
    public TipoCampo Tipo { get; } = tipo;
    public object? Valor { get; set; }
    public System.Collections.IEnumerable? Opciones { get; set; }
    public Func<object, string>? TextoOpcion { get; set; }
    public string? Ayuda { get; set; }
    public string? Placeholder { get; set; }
    /// <summary>true = ocupa media fila (dos campos por fila).</summary>
    public bool Medio { get; set; }
    public bool Obligatorio { get; set; }
}

/// <summary>
/// Formulario modal construido por código: evita repetir XAML en editores simples
/// (clientes, proveedores, usuarios, abonos, ajustes, etc.).
/// </summary>
public class FormularioWindow : VentanaDialogo
{
    private readonly List<Campo> _campos;
    private readonly Dictionary<string, FrameworkElement> _controles = new();
    private readonly TextBlock _error;
    private readonly Func<Dictionary<string, object?>, Task<string?>>? _alGuardar;

    public Dictionary<string, object?> Valores { get; } = new();

    public FormularioWindow(string titulo, string? subtitulo, IEnumerable<Campo> campos,
        Func<Dictionary<string, object?>, Task<string?>>? alGuardar = null, string textoBoton = "Guardar", double ancho = 460)
    {
        Title = titulo;
        Subtitulo = subtitulo ?? "";
        _campos = campos.ToList();
        _alGuardar = alGuardar;

        var raiz = new StackPanel { Width = ancho };
        var grilla = new WrapPanel { Orientation = Orientation.Horizontal };
        raiz.Children.Add(grilla);

        foreach (var c in _campos)
        {
            var bloque = new StackPanel { Margin = new Thickness(0, 0, c.Medio ? 12 : 0, 14), Width = c.Medio ? (ancho - 12) / 2 : ancho };
            if (c.Medio && _campos.IndexOf(c) % 2 == 1) bloque.Margin = new Thickness(0, 0, 0, 14);
            if (c.Tipo != TipoCampo.Check)
                bloque.Children.Add(new TextBlock { Text = c.Etiqueta + (c.Obligatorio ? " *" : ""), Style = (Style)FindResource("Etiqueta") });

            FrameworkElement control = c.Tipo switch
            {
                TipoCampo.Password => new PasswordBox(),
                TipoCampo.Opciones => CrearCombo(c),
                TipoCampo.Check => new CheckBox { Content = c.Etiqueta, IsChecked = c.Valor as bool? ?? false },
                TipoCampo.TextoLargo => new TextBox { Text = c.Valor?.ToString() ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 70, VerticalContentAlignment = VerticalAlignment.Top },
                TipoCampo.Monto => new TextBox { Text = c.Valor is decimal d ? d.ToString("0.00", CultureInfo.InvariantCulture) : c.Valor?.ToString() ?? "", HorizontalContentAlignment = HorizontalAlignment.Right },
                _ => new TextBox { Text = c.Valor?.ToString() ?? "" }
            };
            if (control is TextBox tb)
            {
                if (c.Placeholder is not null) Ayuda.SetPlaceholder(tb, c.Placeholder);
                if (c.Tipo is TipoCampo.Monto or TipoCampo.Entero) tb.PreviewTextInput += SoloNumeros;
                tb.GotKeyboardFocus += (_, _) => tb.SelectAll();
            }
            bloque.Children.Add(control);
            if (!string.IsNullOrWhiteSpace(c.Ayuda))
                bloque.Children.Add(new TextBlock { Text = c.Ayuda, Style = (Style)FindResource("Secundario"), FontSize = 11.5, Margin = new Thickness(2, 4, 0, 0) });
            _controles[c.Clave] = control;
            grilla.Children.Add(bloque);
        }

        _error = new TextBlock
        {
            Foreground = (System.Windows.Media.Brush)FindResource("Peligro"), TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10), Visibility = Visibility.Collapsed, FontWeight = FontWeights.SemiBold
        };
        raiz.Children.Add(_error);

        var botones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancelar = new Button { Content = "Cancelar", Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
        cancelar.Click += (_, _) => DialogResult = false;
        var aceptar = new Button { Content = textoBoton, IsDefault = true, Style = (Style)FindResource("BotonPrimario") };
        Ayuda.SetIcono(aceptar, "");
        aceptar.Click += async (_, _) => await AceptarAsync(aceptar);
        botones.Children.Add(cancelar);
        botones.Children.Add(aceptar);
        raiz.Children.Add(botones);
        Content = raiz;

        Loaded += (_, _) =>
        {
            var primero = _controles.Values.FirstOrDefault(x => x is TextBox or PasswordBox);
            primero?.Focus();
        };
    }

    private ComboBox CrearCombo(Campo c)
    {
        var combo = new ComboBox { ItemsSource = c.Opciones, SelectedItem = c.Valor };
        if (c.TextoOpcion is not null)
        {
            var conv = c.TextoOpcion;
            combo.ItemTemplate = new DataTemplate();
            var fabrica = new FrameworkElementFactory(typeof(TextBlock));
            fabrica.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding { Converter = new FuncConverter(conv) });
            combo.ItemTemplate.VisualTree = fabrica;
        }
        return combo;
    }

    private static void SoloNumeros(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(ch => char.IsDigit(ch) || ch is '.' or ',');

    private async Task AceptarAsync(Button boton)
    {
        _error.Visibility = Visibility.Collapsed;
        Valores.Clear();
        foreach (var c in _campos)
        {
            var ctrl = _controles[c.Clave];
            object? valor = ctrl switch
            {
                PasswordBox pb => pb.Password,
                ComboBox cb => cb.SelectedItem,
                CheckBox ch => ch.IsChecked == true,
                TextBox tb when c.Tipo == TipoCampo.Monto => ParsearDecimal(tb.Text),
                TextBox tb when c.Tipo == TipoCampo.Entero => int.TryParse(tb.Text.Trim(), out var n) ? n : null,
                TextBox tb => tb.Text.Trim(),
                _ => null
            };
            if (c.Obligatorio && (valor is null || valor is string s && s.Length == 0))
            {
                MostrarError($"El campo \"{c.Etiqueta}\" es obligatorio.");
                ctrl.Focus();
                return;
            }
            if (c.Tipo is TipoCampo.Monto or TipoCampo.Entero && valor is null && _controles[c.Clave] is TextBox { Text.Length: > 0 })
            {
                MostrarError($"\"{c.Etiqueta}\" debe ser un número válido.");
                return;
            }
            Valores[c.Clave] = valor;
        }

        if (_alGuardar is not null)
        {
            boton.IsEnabled = false;
            try
            {
                var error = await _alGuardar(Valores);
                if (error is not null) { MostrarError(error); return; }
            }
            catch (Exception ex) { MostrarError(ex.GetBaseException().Message); return; }
            finally { boton.IsEnabled = true; }
        }
        DialogResult = true;
    }

    private void MostrarError(string mensaje)
    {
        _error.Text = mensaje;
        _error.Visibility = Visibility.Visible;
    }

    public static decimal? ParsearDecimal(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        texto = texto.Trim().Replace(',', '.');
        return decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    private sealed class FuncConverter(Func<object, string> f) : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type t, object p, CultureInfo c) => value is null ? "" : f(value);
        public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
    }
}
