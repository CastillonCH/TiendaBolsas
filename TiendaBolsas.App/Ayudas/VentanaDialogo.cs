using System.Windows;
using System.Windows.Input;

namespace TiendaBolsas.App.Ayudas;

/// <summary>Ventana modal con bordes redondeados, sombra y barra de título propia.</summary>
public class VentanaDialogo : Window
{
    public static readonly DependencyProperty SubtituloProperty =
        DependencyProperty.Register(nameof(Subtitulo), typeof(string), typeof(VentanaDialogo), new PropertyMetadata(""));

    public string Subtitulo
    {
        get => (string)GetValue(SubtituloProperty);
        set => SetValue(SubtituloProperty, value);
    }

    public VentanaDialogo()
    {
        SetResourceReference(StyleProperty, "Dialogo");
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        // En laptops de 768 px el diálogo no debe salirse de la pantalla: se agrega barra de desplazamiento.
        MaxHeight = SystemParameters.WorkArea.Height - 10;
        Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
        if (Owner == this) Owner = null;
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => { DialogResult = false; }));
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
        };
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not System.Windows.Controls.TextBox) 
                try { DragMove(); } catch { /* ignorar */ }
        };
    }

    protected void Cerrar(bool resultado)
    {
        DialogResult = resultado;
    }
}
