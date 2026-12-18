using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Microsoft.Win32;
using TiendaBolsas.App.Ayudas;

namespace TiendaBolsas.App.Dialogos;

/// <summary>
/// Muestra una sola vez una clave (de recuperación o temporal) con opciones para copiarla, guardarla o imprimirla.
/// Con <c>exigirConfirmacion</c> no deja continuar hasta marcar que se guardó.
/// </summary>
public class SecretoWindow : VentanaDialogo
{
    public SecretoWindow(string titulo, string explicacion, string secreto, string detalleArchivo, bool exigirConfirmacion)
    {
        Title = titulo;
        var raiz = new StackPanel { Width = 460 };
        raiz.Children.Add(new TextBlock
        {
            Text = explicacion, TextWrapping = TextWrapping.Wrap, FontSize = 13.5, Margin = new Thickness(0, 0, 0, 16),
            Foreground = (Brush)FindResource("Texto")
        });

        var caja = new Border
        {
            Background = (Brush)FindResource("PrimarioSuave"), BorderBrush = (Brush)FindResource("Primario"),
            BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 18, 16, 18),
            Child = new TextBlock
            {
                Text = secreto, FontFamily = new FontFamily("Consolas"), FontSize = 26, FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("PrimarioOscuro"), HorizontalAlignment = HorizontalAlignment.Center
            }
        };
        Animar.EstablecerEntrada(caja, true);
        raiz.Children.Add(caja);

        var acciones = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 16) };
        var copiar = Boton("Copiar", "\uE8C8");
        copiar.Click += (_, _) =>
        {
            try { Clipboard.SetText(secreto); copiar.Content = "Copiada"; }
            catch { /* portapapeles ocupado */ }
        };
        var guardar = Boton("Guardar en archivo", "\uE74E");
        guardar.Click += (_, _) =>
        {
            var d = new SaveFileDialog
            {
                Filter = "Texto (*.txt)|*.txt", FileName = "Clave Tienda de Bolsas.txt",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };
            if (d.ShowDialog() != true) return;
            File.WriteAllText(d.FileName, $"{titulo}\r\n{detalleArchivo}\r\n\r\n    {secreto}\r\n\r\nGenerada el {DateTime.Now:dd/MM/yyyy HH:mm}.\r\n");
            guardar.Content = "Guardada";
        };
        var imprimir = Boton("Imprimir", "\uE749");
        imprimir.Click += (_, _) => Imprimir(titulo, detalleArchivo, secreto);
        acciones.Children.Add(copiar);
        acciones.Children.Add(guardar);
        acciones.Children.Add(imprimir);
        raiz.Children.Add(acciones);

        var continuar = new Button
        {
            Content = "Continuar", Style = (Style)FindResource("BotonPrimario"), MinWidth = 120,
            HorizontalAlignment = HorizontalAlignment.Right, IsEnabled = !exigirConfirmacion
        };
        continuar.Click += (_, _) => DialogResult = true;
        if (exigirConfirmacion)
        {
            var check = new CheckBox
            {
                Content = "Ya la guardé en un lugar seguro. Entiendo que no se volverá a mostrar.",
                Margin = new Thickness(0, 0, 0, 14)
            };
            check.Checked += (_, _) => continuar.IsEnabled = true;
            check.Unchecked += (_, _) => continuar.IsEnabled = false;
            raiz.Children.Add(check);
            // No se puede cerrar con Esc sin confirmar.
            Closing += (_, e) => { if (DialogResult != true) e.Cancel = check.IsChecked != true; };
        }
        raiz.Children.Add(continuar);
        Content = raiz;
    }

    private Button Boton(string texto, string icono)
    {
        var b = new Button { Content = texto, Margin = new Thickness(4, 0, 4, 0), Padding = new Thickness(12, 7, 12, 7) };
        Ayuda.SetIcono(b, icono);
        return b;
    }

    private static void Imprimir(string titulo, string detalle, string secreto)
    {
        var dlg = new PrintDialog();
        if (dlg.ShowDialog() != true) return;
        var doc = new FlowDocument { PagePadding = new Thickness(60), FontFamily = new FontFamily("Segoe UI"), ColumnWidth = 600 };
        doc.Blocks.Add(new Paragraph(new Run(titulo)) { FontSize = 20, FontWeight = FontWeights.Bold });
        doc.Blocks.Add(new Paragraph(new Run(detalle)) { FontSize = 13 });
        doc.Blocks.Add(new Paragraph(new Run(secreto)) { FontSize = 30, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, Margin = new Thickness(0, 20, 0, 20) });
        doc.Blocks.Add(new Paragraph(new Run($"Impreso el {DateTime.Now:dd/MM/yyyy HH:mm}. Guárdalo en un lugar seguro.")) { FontSize = 11 });
        dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, titulo);
    }
}
