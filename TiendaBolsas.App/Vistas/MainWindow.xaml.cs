using System.Windows;
using System.Windows.Input;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class MainWindow : Window
{
    private const double AnchoCompacto = 1300;

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;

        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(DashboardViewModel)), Key.F1, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(PuntoVentaViewModel)), Key.F2, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(CatalogoViewModel)), Key.F3, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(ClientesViewModel)), Key.F4, ModifierKeys.None));

        // En pantallas pequeñas (laptops 1366x768 con zoom) el menú se reduce a íconos.
        SizeChanged += (_, _) =>
        {
            var compacto = ActualWidth < AnchoCompacto;
            if (vm.MenuCompacto == compacto && ColMenu.Width.Value > 0) return;
            vm.MenuCompacto = compacto;
            ColMenu.Width = new GridLength(compacto ? 84 : 248);
            Cabecera.Margin = compacto ? new Thickness(21, 24, 0, 26) : new Thickness(22, 24, 16, 26);
            TarjetaUsuario.Padding = compacto ? new Thickness(4) : new Thickness(12);
        };
    }

    private sealed class AsyncNav(MainViewModel vm, Type destino) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public async void Execute(object? parameter) => await vm.IrAAsync(destino);
    }
}
