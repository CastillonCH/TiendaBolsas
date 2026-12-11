using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class ReportesViewModel(IReporteService reportes, INotificador notificador) : VistaModeloBase
{
    [ObservableProperty] private DateTime _desde = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    [ObservableProperty] private DateTime _hasta = DateTime.Today;
    [ObservableProperty] private ReporteVentas? _reporte;
    [ObservableProperty] private decimal _maximoDia = 1;
    [ObservableProperty] private decimal _maximoProducto = 1;
    [ObservableProperty] private decimal _margen;

    public override Task CargarAsync() => Ejecutar(Generar);

    [RelayCommand]
    private async Task Generar()
    {
        if (Hasta < Desde) (Desde, Hasta) = (Hasta, Desde);
        Reporte = await reportes.VentasAsync(Desde, Hasta);
        MaximoDia = Math.Max(1, Reporte.PorDia.Select(d => d.Total).DefaultIfEmpty(0).Max());
        MaximoProducto = Math.Max(1, Reporte.TopProductos.Select(d => d.Total).DefaultIfEmpty(0).Max());
        Margen = Reporte.Total == 0 ? 0 : Math.Round(Reporte.Utilidad / Reporte.Total * 100, 1);
    }

    [RelayCommand]
    private Task Periodo(string cual)
    {
        var hoy = DateTime.Today;
        (Desde, Hasta) = cual switch
        {
            "hoy" => (hoy, hoy),
            "semana" => (hoy.AddDays(-6), hoy),
            "mes" => (new DateTime(hoy.Year, hoy.Month, 1), hoy),
            "anterior" => (new DateTime(hoy.Year, hoy.Month, 1).AddMonths(-1), new DateTime(hoy.Year, hoy.Month, 1).AddDays(-1)),
            _ => (Desde, Hasta)
        };
        return Ejecutar(Generar);
    }

    [RelayCommand]
    private async Task ExportarAsync()
    {
        var ruta = Dialogos.GuardarArchivo("Excel|*.xlsx", $"Reporte_{Desde:yyyyMMdd}_{Hasta:yyyyMMdd}.xlsx");
        if (ruta is null) return;
        await Ejecutar(async () =>
        {
            await reportes.ExportarExcelAsync(Desde, Hasta, ruta);
            notificador.Exito("Reporte exportado a Excel.");
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        });
    }
}
