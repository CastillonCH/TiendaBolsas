using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class ComprobantesViewModel(IVentaService ventas, IFacturacionService facturacion, ISesion sesion, INotificador notificador) : VistaModeloBase
{
    private List<Venta> _todas = [];
    public ObservableCollection<Venta> Ventas { get; } = [];
    public bool EsAdmin => sesion.EsAdministrador;

    [ObservableProperty] private DateTime _desde = DateTime.Today;
    [ObservableProperty] private DateTime _hasta = DateTime.Today;
    [ObservableProperty] private string _busqueda = "";
    [ObservableProperty] private string _filtroEstado = "Todos";
    [ObservableProperty] private Venta? _seleccionada;
    [ObservableProperty] private Venta? _detalle;
    [ObservableProperty] private decimal _totalPeriodo;
    [ObservableProperty] private int _pendientes;

    public string[] Estados { get; } = ["Todos", "Pendientes SUNAT", "Aceptados", "Rechazados", "Anulados", "Notas de venta"];

    public override Task CargarAsync() => Ejecutar(Buscar);

    [RelayCommand]
    private async Task Buscar()
    {
        var id = Seleccionada?.Id;
        _todas = await ventas.ListarAsync(Desde, Hasta, Busqueda);
        Filtrar();
        Seleccionada = Ventas.FirstOrDefault(v => v.Id == id) ?? Ventas.FirstOrDefault();
    }

    partial void OnFiltroEstadoChanged(string value) => Filtrar();
    partial void OnSeleccionadaChanged(Venta? value) => _ = CargarDetalleAsync();

    [RelayCommand]
    private Task Hoy()
    {
        Desde = Hasta = DateTime.Today;
        return Buscar();
    }

    [RelayCommand]
    private Task EsteMes()
    {
        Desde = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        Hasta = DateTime.Today;
        return Buscar();
    }

    private void Filtrar()
    {
        IEnumerable<Venta> q = _todas;
        q = FiltroEstado switch
        {
            "Pendientes SUNAT" => q.Where(v => v.Comprobante?.Estado is EstadoComprobante.Pendiente or EstadoComprobante.Error),
            "Aceptados" => q.Where(v => v.Comprobante?.Estado == EstadoComprobante.Aceptado),
            "Rechazados" => q.Where(v => v.Comprobante?.Estado == EstadoComprobante.Rechazado),
            "Anulados" => q.Where(v => v.Estado == EstadoVenta.Anulada),
            "Notas de venta" => q.Where(v => v.TipoComprobante == TipoComprobante.NotaVenta),
            _ => q
        };
        Ventas.Clear();
        foreach (var v in q) Ventas.Add(v);
        TotalPeriodo = _todas.Where(v => v.Estado == EstadoVenta.Emitida).Sum(v => v.Total);
        Pendientes = _todas.Count(v => v.Comprobante?.Estado is EstadoComprobante.Pendiente or EstadoComprobante.Error or EstadoComprobante.Rechazado);
    }

    private async Task CargarDetalleAsync() =>
        Detalle = Seleccionada is null ? null : await ventas.ObtenerAsync(Seleccionada.Id);

    [RelayCommand]
    private async Task ReimprimirAsync()
    {
        if (Detalle is not null) await Dialogos.MostrarTicketAsync(Detalle);
    }

    [RelayCommand]
    private async Task ReenviarAsync()
    {
        if (Seleccionada?.Comprobante is null) return;
        await Ejecutar(async () =>
        {
            var r = await facturacion.ReenviarAsync(Seleccionada.Id);
            if (r.Exito) notificador.Exito(r.Mensaje); else notificador.Error(r.Mensaje);
            await Buscar();
        });
    }

    [RelayCommand]
    private async Task EnviarPendientesAsync()
    {
        await Ejecutar(async () =>
        {
            var n = await facturacion.ProcesarPendientesAsync();
            notificador.Info(n == 0 ? "No había comprobantes pendientes." : $"Se procesaron {n} comprobante(s).");
            await Buscar();
            await (App.Principal?.ActualizarContadoresAsync() ?? Task.CompletedTask);
        });
    }

    [RelayCommand]
    private async Task AnularAsync()
    {
        if (Seleccionada is null || Seleccionada.Estado == EstadoVenta.Anulada) return;
        if (!EsAdmin) { notificador.Error("Solo un administrador puede anular."); return; }
        var motivo = Dialogos.PedirTexto("Anular venta",
            $"Se anulará {Seleccionada.NumeroCompleto} por S/ {Seleccionada.Total:N2} y se devolverá el stock. Escribe el motivo:");
        if (string.IsNullOrWhiteSpace(motivo)) return;
        await Ejecutar(async () =>
        {
            var r = await ventas.AnularAsync(Seleccionada.Id, motivo);
            if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
            await Buscar();
        });
    }

    [RelayCommand]
    private void AbrirPdf()
    {
        var url = Detalle?.Comprobante?.EnlacePdf;
        if (!string.IsNullOrWhiteSpace(url)) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
