using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class ClientesViewModel(IClienteService clientes, INotificador notificador) : VistaModeloBase
{
    public ObservableCollection<Cliente> Clientes { get; } = [];
    public ObservableCollection<MovimientoCredito> Movimientos { get; } = [];

    [ObservableProperty] private string _busqueda = "";
    [ObservableProperty] private bool _soloDeudores;
    [ObservableProperty] private Cliente? _seleccionado;
    [ObservableProperty] private decimal _deudaTotal;
    [ObservableProperty] private int _cantidadDeudores;

    public override Task CargarAsync() => Ejecutar(Recargar);

    private async Task Recargar()
    {
        var id = Seleccionado?.Id;
        var lista = await clientes.ListarAsync(Busqueda, SoloDeudores);
        Clientes.Clear();
        foreach (var c in lista) Clientes.Add(c);
        var deudores = await clientes.ListarAsync(soloConDeuda: true);
        DeudaTotal = deudores.Sum(c => c.SaldoDeuda);
        CantidadDeudores = deudores.Count;
        Seleccionado = Clientes.FirstOrDefault(c => c.Id == id) ?? Clientes.FirstOrDefault(c => !c.EsVarios);
    }

    partial void OnBusquedaChanged(string value) => _ = Recargar();
    partial void OnSoloDeudoresChanged(bool value) => _ = Recargar();
    partial void OnSeleccionadoChanged(Cliente? value) => _ = CargarMovimientosAsync();

    private async Task CargarMovimientosAsync()
    {
        Movimientos.Clear();
        if (Seleccionado is null) return;
        foreach (var m in await clientes.MovimientosAsync(Seleccionado.Id)) Movimientos.Add(m);
    }

    [RelayCommand]
    private async Task NuevoAsync()
    {
        var c = await Dialogos.EditarClienteAsync(new Cliente());
        if (c is null) return;
        await Recargar();
        Seleccionado = Clientes.FirstOrDefault(x => x.Id == c.Id);
    }

    [RelayCommand]
    private async Task EditarAsync(Cliente? c)
    {
        c ??= Seleccionado;
        if (c is null || c.EsVarios) return;
        if (await Dialogos.EditarClienteAsync(c) is not null) await Recargar();
    }

    [RelayCommand]
    private async Task AbonarAsync(Cliente? c)
    {
        c ??= Seleccionado;
        if (c is null) return;
        if (c.SaldoDeuda <= 0) { notificador.Info($"{c.Nombre} no tiene deuda pendiente."); return; }
        var abono = Dialogos.PedirAbono(c);
        if (abono is null) return;
        var r = await clientes.RegistrarAbonoAsync(c.Id, abono.Value.Monto, abono.Value.Medio, abono.Value.Nota);
        if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
        await Recargar();
    }
}
