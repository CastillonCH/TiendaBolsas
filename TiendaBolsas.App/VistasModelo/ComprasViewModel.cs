using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class LineaCompra : ObservableObject
{
    public LineaCompra(Producto producto)
    {
        Producto = producto;
        _presentacion = producto.Presentaciones.OrderByDescending(p => p.Factor).First();
        _costo = Math.Round(producto.CostoUnitario * _presentacion.Factor, 2);
    }
    public Producto Producto { get; }
    [ObservableProperty] private Presentacion _presentacion;
    [ObservableProperty] private int _cantidad = 1;
    [ObservableProperty] private decimal _costo;
    public decimal Subtotal => Math.Round(Cantidad * Costo, 2);
    public int Unidades => Cantidad * Presentacion.Factor;
    public event EventHandler? Cambio;
    partial void OnCantidadChanged(int value) => Avisar();
    partial void OnCostoChanged(decimal value) => Avisar();
    partial void OnPresentacionChanged(Presentacion value)
    {
        Costo = Math.Round(Producto.CostoUnitario * value.Factor, 2);
        Avisar();
    }
    private void Avisar()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(Unidades));
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}

public partial class ComprasViewModel(
    ICompraService compras,
    IProveedorService proveedores,
    IProductoService productos,
    INotificador notificador) : VistaModeloBase
{
    public ObservableCollection<Proveedor> Proveedores { get; } = [];
    public ObservableCollection<Producto> Productos { get; } = [];
    public ObservableCollection<LineaCompra> Lineas { get; } = [];
    public ObservableCollection<Compra> Historial { get; } = [];

    [ObservableProperty] private Proveedor? _proveedor;
    [ObservableProperty] private Producto? _productoElegido;
    [ObservableProperty] private string? _numeroDocumento;
    [ObservableProperty] private DateTime _fecha = DateTime.Today;
    [ObservableProperty] private decimal _total;
    [ObservableProperty] private DateTime _desde = DateTime.Today.AddDays(-30);
    [ObservableProperty] private DateTime _hasta = DateTime.Today;
    [ObservableProperty] private Compra? _compraSeleccionada;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        var provId = Proveedor?.Id;
        Proveedores.Clear();
        foreach (var p in await proveedores.ListarAsync()) Proveedores.Add(p);
        Proveedor = Proveedores.FirstOrDefault(p => p.Id == provId) ?? Proveedores.FirstOrDefault();
        Productos.Clear();
        foreach (var p in await productos.ListarAsync()) Productos.Add(p);
        await CargarHistorialAsync();
    });

    partial void OnProductoElegidoChanged(Producto? value)
    {
        if (value is null) return;
        if (Lineas.All(l => l.Producto.Id != value.Id))
        {
            var l = new LineaCompra(value);
            l.Cambio += (_, _) => Total = Lineas.Sum(x => x.Subtotal);
            Lineas.Add(l);
            Total = Lineas.Sum(x => x.Subtotal);
        }
        ProductoElegido = null;
    }

    [RelayCommand]
    private void QuitarLinea(LineaCompra? l)
    {
        if (l is null) return;
        Lineas.Remove(l);
        Total = Lineas.Sum(x => x.Subtotal);
    }

    [RelayCommand]
    private async Task NuevoProveedorAsync()
    {
        if (await Dialogos.EditarProveedorAsync(new Proveedor()))
        {
            Proveedores.Clear();
            foreach (var p in await proveedores.ListarAsync()) Proveedores.Add(p);
            Proveedor = Proveedores.OrderByDescending(p => p.Id).FirstOrDefault();
        }
    }

    [RelayCommand]
    private async Task RegistrarAsync()
    {
        if (Proveedor is null) { Dialogos.Error("Selecciona un proveedor."); return; }
        if (Lineas.Count == 0) { Dialogos.Error("Agrega productos a la compra."); return; }
        if (!Dialogos.Confirmar("Registrar compra", $"Se ingresará la mercadería al stock por un total de S/ {Total:N2}. ¿Continuar?")) return;
        await Ejecutar(async () =>
        {
            var r = await compras.RegistrarAsync(new CompraRequest(Proveedor.Id, NumeroDocumento, Fecha.Date.Add(DateTime.Now.TimeOfDay),
                Lineas.Select(l => new ItemCompraRequest(l.Producto.Id, l.Presentacion.Id, l.Cantidad, l.Costo)).ToList()));
            if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }
            notificador.Exito(r.Mensaje);
            Lineas.Clear();
            Total = 0;
            NumeroDocumento = null;
            Productos.Clear();
            foreach (var p in await productos.ListarAsync()) Productos.Add(p);
            await CargarHistorialAsync();
        });
    }

    [RelayCommand]
    private async Task CargarHistorialAsync()
    {
        Historial.Clear();
        foreach (var c in await compras.ListarAsync(Desde, Hasta)) Historial.Add(c);
    }
}
