using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class DashboardViewModel(IReporteService reportes, IInventarioService inventario, ISesion sesion) : VistaModeloBase
{
    [ObservableProperty] private ResumenDashboard? _resumen;
    [ObservableProperty] private string _saludo = "";
    [ObservableProperty] private decimal _maximoDia;
    public bool EsAdmin => sesion.EsAdministrador;
    public ObservableCollection<Venta> UltimasVentas { get; } = [];
    public ObservableCollection<Producto> StockBajo { get; } = [];
    public ObservableCollection<VentaDiaria> Semana { get; } = [];

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        var hora = DateTime.Now.Hour;
        var parte = hora < 12 ? "Buenos días" : hora < 19 ? "Buenas tardes" : "Buenas noches";
        Saludo = $"{parte}, {sesion.UsuarioActual?.Nombre}";
        Resumen = await reportes.DashboardAsync();

        UltimasVentas.Clear();
        foreach (var v in await reportes.UltimasVentasAsync(8)) UltimasVentas.Add(v);
        StockBajo.Clear();
        foreach (var p in (await inventario.StockBajoAsync()).Take(8)) StockBajo.Add(p);

        var desde = DateTime.Today.AddDays(-6);
        var rep = await reportes.VentasAsync(desde, DateTime.Today);
        Semana.Clear();
        for (var d = desde; d <= DateTime.Today; d = d.AddDays(1))
        {
            var dia = rep.PorDia.FirstOrDefault(x => x.Dia == d);
            Semana.Add(dia ?? new VentaDiaria(d, 0, 0));
        }
        MaximoDia = Math.Max(1, Semana.Max(s => s.Total));
    });

    [RelayCommand]
    private Task IrAVenderAsync() => App.Principal?.IrAAsync(typeof(PuntoVentaViewModel)) ?? Task.CompletedTask;

    [RelayCommand]
    private Task IrAInventarioAsync() => App.Principal?.IrAAsync(typeof(InventarioViewModel)) ?? Task.CompletedTask;
}
