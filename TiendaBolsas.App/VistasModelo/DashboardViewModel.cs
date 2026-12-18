using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class DashboardViewModel(IReporteService reportes, IInventarioService inventario, IConfiguracionService configuracion, ISesion sesion) : VistaModeloBase
{
    [ObservableProperty] private ResumenDashboard? _resumen;
    [ObservableProperty] private string _saludo = "";
    [ObservableProperty] private decimal _maximoDia;
    [ObservableProperty] private string _fecha = "";
    [ObservableProperty] private string _frase = "";
    [ObservableProperty] private string? _avisoFacturacion;
    [ObservableProperty] private bool _enModoPrueba;
    public bool EsAdmin => sesion.EsAdministrador;
    public ObservableCollection<Venta> UltimasVentas { get; } = [];
    public ObservableCollection<Producto> StockBajo { get; } = [];
    public ObservableCollection<VentaDiaria> Semana { get; } = [];

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        var hora = DateTime.Now.Hour;
        var parte = hora < 12 ? "Buenos días" : hora < 19 ? "Buenas tardes" : "Buenas noches";
        Saludo = $"{parte}, {sesion.UsuarioActual?.Nombre?.Split(' ')[0]}";
        var fecha = DateTime.Now.ToString("dddd d 'de' MMMM");
        Fecha = char.ToUpper(fecha[0]) + fecha[1..];
        Resumen = await reportes.DashboardAsync();
        Frase = Resumen.CantidadVentasHoy == 0
            ? "Aún no hay ventas hoy. ¡Que sea un gran día de ventas!"
            : $"Llevas {Resumen.CantidadVentasHoy} venta(s) hoy por S/ {Resumen.VentasHoy:N2}. ¡Sigue así!";

        var c = await configuracion.ObtenerAsync();
        EnModoPrueba = c.ModoFacturacion == Core.Enums.ModoFacturacion.Simulado;
        AvisoFacturacion = !sesion.EsAdministrador ? null : c.ModoFacturacion switch
        {
            Core.Enums.ModoFacturacion.Simulado =>
                "Estás en MODO PRUEBA: las boletas y facturas no se envían a SUNAT y salen marcadas como PRUEBA. No las entregues como comprobantes reales.",
            Core.Enums.ModoFacturacion.Desactivada =>
                "Solo puedes emitir notas de venta. Para emitir boletas y facturas electrónicas configura tu proveedor (Nubefact) con su RUTA y TOKEN.",
            _ => null
        };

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
    private Task IrAConfiguracionAsync() => App.Principal?.IrAAsync(typeof(ConfiguracionViewModel)) ?? Task.CompletedTask;

    [RelayCommand]
    private Task IrAInventarioAsync() => App.Principal?.IrAAsync(typeof(InventarioViewModel)) ?? Task.CompletedTask;
}
