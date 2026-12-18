using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.Servicios;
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

        vm.PropertyChanged += AlCambiarVista;
    }

    private void AlCambiarVista(object? sender, PropertyChangedEventArgs e)
    {
        var vm = (MainViewModel)DataContext;
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.VistaActual):
                Animar.TransicionPagina(Pagina);
                break;
            case nameof(MainViewModel.Aviso) when vm.Aviso is { } aviso:
                MostrarToast(aviso);
                break;
            case nameof(MainViewModel.ModoActual):
                LatirInsignia(vm);
                break;
        }
    }

    /// <summary>El aviso entra desde la derecha y una barra muestra cuánto falta para que se cierre.</summary>
    private void MostrarToast(Aviso aviso)
    {
        IconoToast.Text = aviso.Tipo switch { TipoAviso.Error => "\uE783", TipoAviso.Exito => "\uE73E", _ => "\uE946" };
        var mover = new TranslateTransform(60, 0);
        Toast.RenderTransform = mover;
        mover.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(60, 0, TimeSpan.FromMilliseconds(380))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }
        });
        Toast.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
        var duracion = TimeSpan.FromMilliseconds(MainViewModel.DuracionAviso(aviso));
        ((ScaleTransform)BarraToast.RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0, duracion));
    }

    /// <summary>En modo de prueba el punto de la insignia late para que no pase desapercibido.</summary>
    private void LatirInsignia(MainViewModel vm)
    {
        var latido = new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        PuntoFacturacion.BeginAnimation(OpacityProperty, vm.ModoActual == Core.Enums.ModoFacturacion.Simulado ? latido : null);
    }

    private sealed class AsyncNav(MainViewModel vm, Type destino) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public async void Execute(object? parameter) => await vm.IrAAsync(destino);
    }
}
