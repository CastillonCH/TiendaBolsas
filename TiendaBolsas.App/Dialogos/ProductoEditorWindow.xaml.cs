using System.Windows;
using System.Windows.Controls;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.VistasModelo;

namespace TiendaBolsas.App.Dialogos;

public partial class ProductoEditorWindow : VentanaDialogo
{
    private readonly ProductoEditorViewModel _vm;

    public ProductoEditorWindow(ProductoEditorViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Loaded += (_, _) => TxtNombre.Focus();
    }

    private async void Guardar_Click(object sender, RoutedEventArgs e)
    {
        // Aplica el valor del cuadro de texto que tiene el foco.
        (System.Windows.Input.Keyboard.FocusedElement as TextBox)?.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
        BtnGuardar.IsEnabled = false;
        try
        {
            if (await _vm.GuardarAsync()) DialogResult = true;
        }
        finally { BtnGuardar.IsEnabled = true; }
    }

    private void Cancelar_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private static IEnumerable<T> BuscarHijos<T>(DependencyObject padre) where T : DependencyObject
    {
        for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(padre); i++)
        {
            var hijo = System.Windows.Media.VisualTreeHelper.GetChild(padre, i);
            if (hijo is T t) yield return t;
            foreach (var n in BuscarHijos<T>(hijo)) yield return n;
        }
    }
}
