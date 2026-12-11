using System.Windows.Controls;
using System.Windows.Input;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class CatalogoView : UserControl
{
    public CatalogoView() => InitializeComponent();

    private async void Lista_DobleClic(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CatalogoViewModel vm && vm.Seleccionado is not null)
            await vm.EditarCommand.ExecuteAsync(vm.Seleccionado);
    }
}
