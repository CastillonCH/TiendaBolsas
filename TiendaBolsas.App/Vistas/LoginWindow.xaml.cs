using System.Windows;
using System.Windows.Input;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class LoginWindow : Window
{
    private readonly LoginViewModel _vm;

    public LoginWindow(LoginViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) =>
        {
            await vm.CargarAsync();
            TxtUsuario.Focus();
        };
    }

    private async void Ingresar_Click(object sender, RoutedEventArgs e) => await _vm.IngresarCommand.ExecuteAsync(TxtPassword.Password);

    private async void TxtPassword_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) await _vm.IngresarCommand.ExecuteAsync(TxtPassword.Password);
    }

    private void TxtUsuario_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TxtPassword.Focus();
    }

    private void Salir_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { /* ignorar */ }
    }
}
