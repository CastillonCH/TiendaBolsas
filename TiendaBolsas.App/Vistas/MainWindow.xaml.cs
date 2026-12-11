using System.Windows;
using System.Windows.Input;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;

        // Atajos de teclado globales
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(PuntoVentaViewModel)), Key.F2, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(CatalogoViewModel)), Key.F3, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(ClientesViewModel)), Key.F4, ModifierKeys.None));
        InputBindings.Add(new KeyBinding(new AsyncNav(vm, typeof(DashboardViewModel)), Key.F1, ModifierKeys.None));
    }

    private sealed class AsyncNav(MainViewModel vm, Type destino) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public async void Execute(object? parameter) => await vm.IrAAsync(destino);
    }
}
