using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Vistas;

public partial class PuntoVentaView : UserControl
{
    public PuntoVentaView()
    {
        InitializeComponent();
        Loaded += (_, _) => TxtBuscar.Focus();
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is INotifyPropertyChanged anterior) anterior.PropertyChanged -= AlCambiar;
            if (e.NewValue is INotifyPropertyChanged nuevo) nuevo.PropertyChanged += AlCambiar;
        };
    }

    private void AlCambiar(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PuntoVentaViewModel.VentaExitosa) || ((PuntoVentaViewModel)DataContext).VentaExitosa is null) return;
        CapaExito.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        Animar.Aparecer(TarjetaExito);
        Animar.Aparecer(CheckExito, 220);
        var onda = (ScaleTransform)OndaExito.RenderTransform;
        var crecer = new DoubleAnimation(0.6, 1.25, TimeSpan.FromMilliseconds(900)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        onda.BeginAnimation(ScaleTransform.ScaleXProperty, crecer);
        onda.BeginAnimation(ScaleTransform.ScaleYProperty, crecer);
        OndaExito.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(900)));
    }
}
