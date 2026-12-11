using System.Windows.Controls;

namespace TiendaBolsas.App.Vistas;

public partial class PuntoVentaView : UserControl
{
    public PuntoVentaView()
    {
        InitializeComponent();
        Loaded += (_, _) => TxtBuscar.Focus();
    }
}
