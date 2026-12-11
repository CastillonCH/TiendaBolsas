using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class CajaViewModel(ICajaService cajas, ISesion sesion, INotificador notificador) : VistaModeloBase
{
    public ObservableCollection<MovimientoCaja> Movimientos { get; } = [];
    public ObservableCollection<Caja> Historial { get; } = [];
    public bool EsAdmin => sesion.EsAdministrador;

    [ObservableProperty] private bool _abierta;
    [ObservableProperty] private Caja? _caja;
    [ObservableProperty] private ResumenCaja? _resumen;
    [ObservableProperty] private decimal _montoApertura = 50;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        Caja = sesion.CajaActual;
        Abierta = Caja is not null;
        Movimientos.Clear();
        if (Caja is not null)
        {
            Resumen = await cajas.ResumenAsync(Caja.Id);
            foreach (var m in await cajas.MovimientosAsync(Caja.Id)) Movimientos.Add(m);
        }
        Historial.Clear();
        if (EsAdmin) foreach (var h in await cajas.HistorialAsync()) Historial.Add(h);
    });

    [RelayCommand]
    private async Task AbrirAsync()
    {
        var r = await cajas.AbrirAsync(MontoApertura);
        if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
        await CargarAsync();
    }

    [RelayCommand]
    private async Task MovimientoAsync(string tipo)
    {
        var esIngreso = tipo == "Ingreso";
        var datos = Dialogos.PedirMovimientoCaja(esIngreso);
        if (datos is null) return;
        var r = await cajas.RegistrarMovimientoAsync(esIngreso ? TipoMovimientoCaja.Ingreso : TipoMovimientoCaja.Egreso, datos.Value.Monto, datos.Value.Concepto);
        if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
        await CargarAsync();
    }

    [RelayCommand]
    private async Task CerrarAsync()
    {
        if (Resumen is null) return;
        var contado = Dialogos.PedirMonto("Cerrar caja",
            $"Cuenta el efectivo del cajón. Debería haber S/ {Resumen.EfectivoEsperado:N2}. ¿Cuánto contaste?", Resumen.EfectivoEsperado);
        if (contado is null) return;
        var r = await cajas.CerrarAsync(contado.Value, null);
        if (r.Exito) Dialogos.Info("Cierre de caja", r.Mensaje); else Dialogos.Error(r.Mensaje);
        await CargarAsync();
    }
}
