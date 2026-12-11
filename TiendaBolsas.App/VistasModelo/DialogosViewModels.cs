using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.VistasModelo;

public partial class CobroViewModel : ObservableObject
{
    public CobroViewModel(decimal total, Cliente cliente)
    {
        Total = total;
        Cliente = cliente;
        PermiteCredito = !cliente.EsVarios;
        Efectivo = total;
    }

    public decimal Total { get; }
    public Cliente Cliente { get; }
    public bool PermiteCredito { get; }
    public decimal[] Billetes { get; } = [10, 20, 50, 100, 200];

    [ObservableProperty] private decimal _efectivo;
    [ObservableProperty] private decimal _yape;
    [ObservableProperty] private decimal _plin;
    [ObservableProperty] private decimal _tarjeta;
    [ObservableProperty] private decimal _credito;
    [ObservableProperty] private string? _referencia;

    public decimal Pagado => Efectivo + Yape + Plin + Tarjeta + Credito;
    public decimal Falta => Math.Max(0, CalculadoraPrecios.Redondear(Total - Pagado));
    public decimal Vuelto => Math.Max(0, CalculadoraPrecios.Redondear(Pagado - Total));
    public bool VueltoValido => Yape + Plin + Tarjeta + Credito <= Total;
    public bool Completo => Falta == 0 && VueltoValido;
    public string Mensaje => !VueltoValido ? "Solo el efectivo puede dar vuelto."
        : Falta > 0 ? $"Falta S/ {Falta:N2}" : Vuelto > 0 ? $"Vuelto: S/ {Vuelto:N2}" : "Pago exacto";

    partial void OnEfectivoChanged(decimal value) => Notificar();
    partial void OnYapeChanged(decimal value) => Notificar();
    partial void OnPlinChanged(decimal value) => Notificar();
    partial void OnTarjetaChanged(decimal value) => Notificar();
    partial void OnCreditoChanged(decimal value) => Notificar();

    private void Notificar()
    {
        OnPropertyChanged(nameof(Pagado));
        OnPropertyChanged(nameof(Falta));
        OnPropertyChanged(nameof(Vuelto));
        OnPropertyChanged(nameof(VueltoValido));
        OnPropertyChanged(nameof(Completo));
        OnPropertyChanged(nameof(Mensaje));
    }

    /// <summary>Pone todo el monto en un solo medio de pago.</summary>
    [RelayCommand]
    private void TodoEn(string medio)
    {
        Efectivo = Yape = Plin = Tarjeta = Credito = 0;
        switch (medio)
        {
            case "Efectivo": Efectivo = Total; break;
            case "Yape": Yape = Total; break;
            case "Plin": Plin = Total; break;
            case "Tarjeta": Tarjeta = Total; break;
            case "Credito" when PermiteCredito: Credito = Total; break;
        }
    }

    [RelayCommand]
    private void Billete(decimal monto)
    {
        Yape = Plin = Tarjeta = Credito = 0;
        Efectivo = monto;
    }

    public List<PagoRequest> Pagos()
    {
        var lista = new List<PagoRequest>();
        if (Efectivo > 0) lista.Add(new(MedioPago.Efectivo, Efectivo));
        if (Yape > 0) lista.Add(new(MedioPago.Yape, Yape, Referencia));
        if (Plin > 0) lista.Add(new(MedioPago.Plin, Plin, Referencia));
        if (Tarjeta > 0) lista.Add(new(MedioPago.Tarjeta, Tarjeta, Referencia));
        if (Credito > 0) lista.Add(new(MedioPago.Credito, Credito));
        return lista;
    }
}

public partial class SeleccionarClienteViewModel(IClienteService clientes) : ObservableObject
{
    public ObservableCollection<Cliente> Clientes { get; } = [];
    [ObservableProperty] private string _filtro = "";
    [ObservableProperty] private Cliente? _seleccionado;

    public async Task CargarAsync()
    {
        Clientes.Clear();
        foreach (var c in await clientes.ListarAsync(Filtro)) Clientes.Add(c);
        Seleccionado ??= Clientes.FirstOrDefault();
    }

    partial void OnFiltroChanged(string value) => _ = CargarAsync();

    [RelayCommand]
    private async Task NuevoAsync()
    {
        var c = await App.Dialogos.EditarClienteAsync(new Cliente());
        if (c is null) return;
        Filtro = "";
        await CargarAsync();
        Seleccionado = Clientes.FirstOrDefault(x => x.Id == c.Id);
    }
}
