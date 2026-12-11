using System.Windows;
using System.Windows.Documents;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.App.Servicios;

namespace TiendaBolsas.App.Dialogos;

public partial class TicketWindow : VentanaDialogo
{
    private readonly TicketService _tickets;
    private readonly Func<Task<FlowDocument>> _crear;

    public TicketWindow(TicketService tickets, FlowDocument documento, Func<Task<FlowDocument>> crearCopia)
    {
        InitializeComponent();
        _tickets = tickets;
        _crear = crearCopia;
        Visor.Document = documento;
        Loaded += (_, _) => BtnImprimir.Focus();
    }

    private async void Imprimir_Click(object sender, RoutedEventArgs e) => await ImprimirAsync(false);
    private async void ImprimirCon_Click(object sender, RoutedEventArgs e) => await ImprimirAsync(true);

    private async Task ImprimirAsync(bool preguntar)
    {
        try
        {
            // Se imprime una copia: un FlowDocument no puede estar en el visor y en la impresora a la vez.
            var copia = await _crear();
            await _tickets.ImprimirAsync(copia, preguntar);
            App.Notificador.Exito("Ticket enviado a la impresora.");
            DialogResult = true;
        }
        catch (Exception ex)
        {
            App.Dialogos.Error($"No se pudo imprimir: {ex.Message}");
        }
    }

    private void Cerrar_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
