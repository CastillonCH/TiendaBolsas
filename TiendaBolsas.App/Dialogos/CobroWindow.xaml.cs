using System.Windows;
using System.Windows.Input;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Dialogos;

public partial class CobroWindow : VentanaDialogo
{
    public CobroWindow(CobroViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        Loaded += (_, _) => { TxtEfectivo.Focus(); TxtEfectivo.SelectAll(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F10 && vm.Completo) { DialogResult = true; e.Handled = true; }
        };
    }

    private void Confirmar_Click(object sender, RoutedEventArgs e)
    {
        // Asegura que el último valor tecleado se aplique antes de cerrar.
        (Keyboard.FocusedElement as FrameworkElement)?.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        if (((CobroViewModel)DataContext).Completo) DialogResult = true;
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
