using System.Windows;
using System.Windows.Controls;

namespace TiendaBolsas.App.Ayudas;

/// <summary>
/// Caja de contraseña con marca de agua y "ojito". La contraseña no se expone por enlace de datos
/// (buena práctica de seguridad): se lee solo al momento de ingresar.
/// </summary>
public partial class CajaPassword : UserControl
{
    private bool _mostrando;
    private bool _sincronizando;

    public static readonly DependencyProperty PlaceholderProperty =
        DependencyProperty.Register(nameof(Placeholder), typeof(string), typeof(CajaPassword), new PropertyMetadata("Contraseña"));

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public CajaPassword() => InitializeComponent();

    public string Password => _mostrando ? Txt.Text : Pwd.Password;

    public void Limpiar()
    {
        Pwd.Clear();
        Txt.Clear();
    }

    public void Enfocar()
    {
        if (_mostrando) Txt.Focus(); else Pwd.Focus();
    }

    private void Ojo_Click(object sender, RoutedEventArgs e)
    {
        _mostrando = !_mostrando;
        _sincronizando = true;
        if (_mostrando) Txt.Text = Pwd.Password; else Pwd.Password = Txt.Text;
        _sincronizando = false;
        Txt.Visibility = _mostrando ? Visibility.Visible : Visibility.Collapsed;
        Pwd.Visibility = _mostrando ? Visibility.Collapsed : Visibility.Visible;
        Ayuda.SetIcono(Ojo, _mostrando ? "" : "");
        Ojo.ToolTip = _mostrando ? "Ocultar contraseña" : "Mostrar contraseña";
        if (_mostrando) Txt.CaretIndex = Txt.Text.Length;
        Enfocar();
    }

    private void Pwd_PasswordChanged(object sender, RoutedEventArgs e) => ActualizarMarca();

    private void Txt_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_sincronizando) return;
        ActualizarMarca();
    }

    private void ActualizarMarca() => Marca.Visibility = Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void Enfocado(object sender, RoutedEventArgs e)
    {
        Borde.BorderBrush = (System.Windows.Media.Brush)FindResource("Primario");
        Borde.BorderThickness = new Thickness(2);
    }

    private void Desenfocado(object sender, RoutedEventArgs e)
    {
        Borde.BorderBrush = (System.Windows.Media.Brush)FindResource("BordeFuerte");
        Borde.BorderThickness = new Thickness(1);
    }
}
