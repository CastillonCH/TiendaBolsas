using System.Windows.Controls;
using System.Windows.Input;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class ClientesView : UserControl
{
    public ClientesView() => InitializeComponent();

    private async void Tabla_DobleClic(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ClientesViewModel vm) await vm.EditarCommand.ExecuteAsync(null);
    }
}
