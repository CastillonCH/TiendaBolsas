using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.VistasModelo;

public partial class InventarioViewModel(IProductoService productos, IInventarioService inventario, ISesion sesion, INotificador notificador) : VistaModeloBase
{
    private List<Producto> _todos = [];
    public ObservableCollection<Producto> Productos { get; } = [];
    public ObservableCollection<MovimientoStock> Kardex { get; } = [];
    public bool EsAdmin => sesion.EsAdministrador;

    [ObservableProperty] private string _busqueda = "";
    [ObservableProperty] private bool _soloStockBajo;
    [ObservableProperty] private Producto? _seleccionado;
    [ObservableProperty] private decimal _valorizado;
    [ObservableProperty] private int _cantidadStockBajo;
    [ObservableProperty] private int _totalUnidades;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        var id = Seleccionado?.Id;
        _todos = await productos.ListarAsync();
        Valorizado = Math.Round(_todos.Sum(p => p.StockUnidades * p.CostoUnitario), 2);
        CantidadStockBajo = _todos.Count(p => p.StockBajo);
        TotalUnidades = _todos.Sum(p => p.StockUnidades);
        Filtrar();
        Seleccionado = Productos.FirstOrDefault(p => p.Id == id) ?? Productos.FirstOrDefault();
    });

    partial void OnBusquedaChanged(string value) => Filtrar();
    partial void OnSoloStockBajoChanged(bool value) => Filtrar();
    partial void OnSeleccionadoChanged(Producto? value) => _ = CargarKardexAsync();

    private void Filtrar()
    {
        IEnumerable<Producto> q = _todos;
        if (SoloStockBajo) q = q.Where(p => p.StockBajo);
        if (!string.IsNullOrWhiteSpace(Busqueda))
        {
            q = q.Where(p => Texto.Coincide(Busqueda, p.Nombre, p.Codigo, p.Medida, p.Color, p.Categoria?.Nombre));
        }
        Productos.Clear();
        foreach (var p in q.OrderBy(p => p.StockBajo ? 0 : 1).ThenBy(p => p.Nombre)) Productos.Add(p);
    }

    private async Task CargarKardexAsync()
    {
        Kardex.Clear();
        if (Seleccionado is null) return;
        foreach (var m in await inventario.KardexAsync(Seleccionado.Id)) Kardex.Add(m);
    }

    [RelayCommand]
    private async Task AjustarAsync(Producto? p)
    {
        p ??= Seleccionado;
        if (p is null) return;
        if (!EsAdmin) { notificador.Error("Solo un administrador puede ajustar el stock."); return; }
        if (await Dialogos.AjustarStockAsync(p)) await CargarAsync();
    }

    [RelayCommand]
    private Task IrACompras() => App.Principal?.IrAAsync(typeof(ComprasViewModel)) ?? Task.CompletedTask;
}
