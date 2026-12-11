using System.Windows;
using System.Windows.Input;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Dialogos;

public partial class SeleccionarClienteWindow : VentanaDialogo
{
    private readonly SeleccionarClienteViewModel _vm;

    public SeleccionarClienteWindow(SeleccionarClienteViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += async (_, _) => { await vm.CargarAsync(); TxtFiltro.Focus(); };
    }

    private void Elegir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.Seleccionado is not null) DialogResult = true;
    }

    private void Tabla_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Elegir_Click(sender, e);

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
