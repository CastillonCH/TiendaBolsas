using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.VistasModelo;

public partial class CatalogoViewModel(
    IProductoService productos,
    ICategoriaService categorias,
    ICatalogoPdfService catalogoPdf,
    ISesion sesion,
    INotificador notificador) : VistaModeloBase
{
    private List<Producto> _todos = [];

    public ObservableCollection<Producto> Productos { get; } = [];
    public ObservableCollection<Categoria> Categorias { get; } = [];
    public bool EsAdmin => sesion.EsAdministrador;

    [ObservableProperty] private string _busqueda = "";
    [ObservableProperty] private Categoria? _categoriaSeleccionada;
    [ObservableProperty] private bool _vistaTarjetas = true;
    [ObservableProperty] private bool _mostrarInactivos;
    [ObservableProperty] private Producto? _seleccionado;
    [ObservableProperty] private int _totalProductos;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        _todos = await productos.ListarAsync(soloActivos: !MostrarInactivos);
        var seleccion = CategoriaSeleccionada?.Id ?? 0;
        Categorias.Clear();
        Categorias.Add(new Categoria { Id = 0, Nombre = "Todas" });
        foreach (var c in await categorias.ListarAsync()) Categorias.Add(c);
        CategoriaSeleccionada = Categorias.FirstOrDefault(c => c.Id == seleccion) ?? Categorias[0];
        Filtrar();
    });

    partial void OnBusquedaChanged(string value) => Filtrar();
    partial void OnCategoriaSeleccionadaChanged(Categoria? value) => Filtrar();
    partial void OnMostrarInactivosChanged(bool value) => _ = CargarAsync();

    private void Filtrar()
    {
        IEnumerable<Producto> q = _todos;
        if (CategoriaSeleccionada is { Id: > 0 } c) q = q.Where(p => p.CategoriaId == c.Id);
        if (!string.IsNullOrWhiteSpace(Busqueda))
        {
            q = q.Where(p => Texto.Coincide(Busqueda, p.Nombre, p.Codigo, p.Medida, p.Color, p.Material, p.Descripcion, p.Categoria?.Nombre));
        }
        Productos.Clear();
        foreach (var p in q) Productos.Add(p);
        TotalProductos = Productos.Count;
    }

    [RelayCommand]
    private async Task NuevoAsync()
    {
        if (!EsAdmin) return;
        if (await Dialogos.EditarProductoAsync(null)) await CargarAsync();
    }

    [RelayCommand]
    private async Task EditarAsync(Producto? p)
    {
        p ??= Seleccionado;
        if (p is null || !EsAdmin) return;
        if (await Dialogos.EditarProductoAsync(p.Id)) await CargarAsync();
    }

    [RelayCommand]
    private async Task CambiarEstadoAsync(Producto? p)
    {
        if (p is null || !EsAdmin) return;
        var activar = !p.Activo;
        if (!activar && !Dialogos.Confirmar("Desactivar producto", $"¿Desactivar \"{p.Nombre}\"? Ya no aparecerá en ventas ni en el catálogo."))
            return;
        var r = await productos.CambiarEstadoAsync(p.Id, activar);
        notificador.Exito(r.Mensaje);
        await CargarAsync();
    }

    [RelayCommand]
    private async Task CategoriasAsync()
    {
        if (!EsAdmin) return;
        await Dialogos.GestionarCategoriasAsync();
        await CargarAsync();
    }

    [RelayCommand]
    private async Task ExportarPdfAsync()
    {
        var ruta = Dialogos.GuardarArchivo("Catálogo PDF|*.pdf", $"Catalogo_{DateTime.Now:yyyyMMdd}.pdf");
        if (ruta is null) return;
        var conPrecios = Dialogos.Confirmar("Catálogo en PDF", "¿Incluir los precios en el catálogo?", "Con precios", "Sin precios");
        await Ejecutar(async () =>
        {
            var cat = CategoriaSeleccionada is { Id: > 0 } c ? c.Id : (int?)null;
            await Task.Run(() => catalogoPdf.GenerarAsync(ruta, cat, conPrecios));
            notificador.Exito("Catálogo generado. Puedes enviarlo por WhatsApp.");
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        });
    }
}

public partial class PresentacionEditable : ObservableObject
{
    public int Id { get; set; }
    [ObservableProperty] private string _nombre = "Unidad";
    [ObservableProperty] private int _factor = 1;
    [ObservableProperty] private decimal _precioMenor;
    [ObservableProperty] private decimal _precioMayor;
    [ObservableProperty] private int _cantidadMayor;
    [ObservableProperty] private string? _codigoBarras;

    public static PresentacionEditable Desde(Presentacion p) => new()
    {
        Id = p.Id, Nombre = p.Nombre, Factor = p.Factor, PrecioMenor = p.PrecioMenor, PrecioMayor = p.PrecioMayor,
        CantidadMayor = p.CantidadMayor, CodigoBarras = p.CodigoBarras
    };

    public Presentacion ARegistro() => new()
    {
        Id = Id, Nombre = Nombre, Factor = Factor, PrecioMenor = PrecioMenor, PrecioMayor = PrecioMayor,
        CantidadMayor = CantidadMayor, CodigoBarras = CodigoBarras
    };
}

public partial class ProductoEditorViewModel(IProductoService productos, ICategoriaService categorias) : ObservableObject
{
    public ObservableCollection<Categoria> Categorias { get; } = [];
    public ObservableCollection<PresentacionEditable> Presentaciones { get; } = [];

    [ObservableProperty] private int _id;
    [ObservableProperty] private string _codigo = "";
    [ObservableProperty] private string _nombre = "";
    [ObservableProperty] private string? _descripcion;
    [ObservableProperty] private Categoria? _categoria;
    [ObservableProperty] private string? _medida;
    [ObservableProperty] private string? _color;
    [ObservableProperty] private string? _material;
    [ObservableProperty] private string? _grosor;
    [ObservableProperty] private int _stockInicial;
    [ObservableProperty] private int _stockActual;
    [ObservableProperty] private int _stockMinimo = 100;
    [ObservableProperty] private decimal _costoUnitario;
    [ObservableProperty] private bool _activo = true;
    [ObservableProperty] private string? _imagenActual;
    [ObservableProperty] private string? _rutaImagenNueva;
    [ObservableProperty] private bool _quitarImagen;
    [ObservableProperty] private string _error = "";

    public bool EsNuevo => Id == 0;

    /// <summary>Cuando la persona corrige algo, el mensaje de error anterior desaparece.</summary>
    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is not (nameof(Error) or nameof(VistaPrevia)) && !string.IsNullOrEmpty(Error)) Error = "";
    }

    private void Vigilar(PresentacionEditable p)
    {
        p.PropertyChanged += (_, _) => { if (!string.IsNullOrEmpty(Error)) Error = ""; };
        Presentaciones.Add(p);
    }
    public string Titulo => EsNuevo ? "Nuevo producto" : "Editar producto";

    /// <summary>Ruta completa de la imagen a mostrar en la vista previa.</summary>
    public string? VistaPrevia => RutaImagenNueva ?? (QuitarImagen ? null : productos.RutaImagen(ImagenActual));

    partial void OnRutaImagenNuevaChanged(string? value) => OnPropertyChanged(nameof(VistaPrevia));
    partial void OnQuitarImagenChanged(bool value) => OnPropertyChanged(nameof(VistaPrevia));

    public async Task CargarAsync(int? id)
    {
        foreach (var c in await categorias.ListarAsync()) Categorias.Add(c);
        if (id is null)
        {
            Codigo = await productos.SiguienteCodigoAsync();
            Categoria = Categorias.FirstOrDefault();
            Vigilar(new PresentacionEditable { Nombre = "Unidad", Factor = 1 });
            Vigilar(new PresentacionEditable { Nombre = "Ciento", Factor = 100 });
            return;
        }
        var p = await productos.ObtenerAsync(id.Value) ?? throw new InvalidOperationException("Producto no encontrado.");
        Id = p.Id; Codigo = p.Codigo; Nombre = p.Nombre; Descripcion = p.Descripcion;
        Categoria = Categorias.FirstOrDefault(c => c.Id == p.CategoriaId);
        Medida = p.Medida; Color = p.Color; Material = p.Material; Grosor = p.Grosor;
        StockActual = p.StockUnidades; StockMinimo = p.StockMinimo; CostoUnitario = p.CostoUnitario; Activo = p.Activo;
        ImagenActual = p.Imagen;
        foreach (var pr in p.Presentaciones) Vigilar(PresentacionEditable.Desde(pr));
        OnPropertyChanged(nameof(EsNuevo));
        OnPropertyChanged(nameof(Titulo));
        OnPropertyChanged(nameof(VistaPrevia));
    }

    [RelayCommand]
    private void ElegirImagen()
    {
        var ruta = App.Dialogos.AbrirImagen();
        if (ruta is not null) UsarImagen(ruta);
    }

    /// <summary>Prepara la foto (cuadrada, centrada, fondo blanco) antes de mostrarla y guardarla.</summary>
    public void UsarImagen(string ruta)
    {
        try
        {
            RutaImagenNueva = Imagenes.NormalizarProducto(ruta);
            QuitarImagen = false;
        }
        catch
        {
            Error = "No se pudo abrir esa imagen. Usa una foto JPG o PNG.";
        }
    }

    [RelayCommand]
    private void BorrarImagen()
    {
        RutaImagenNueva = null;
        QuitarImagen = true;
    }

    [RelayCommand]
    private void AgregarPresentacion()
    {
        var siguiente = Presentaciones.Count switch
        {
            0 => new PresentacionEditable { Nombre = "Unidad", Factor = 1 },
            1 => new PresentacionEditable { Nombre = "Ciento", Factor = 100 },
            2 => new PresentacionEditable { Nombre = "Millar", Factor = 1000 },
            _ => new PresentacionEditable { Nombre = "Paquete", Factor = 50 }
        };
        Vigilar(siguiente);
    }

    [RelayCommand]
    private void QuitarPresentacion(PresentacionEditable? p)
    {
        if (p is not null) Presentaciones.Remove(p);
    }

    /// <summary>Calcula precios sugeridos a partir del costo y un margen.</summary>
    [RelayCommand]
    private void SugerirPrecios()
    {
        if (CostoUnitario <= 0) { Error = "Ingresa primero el costo por unidad."; return; }
        foreach (var p in Presentaciones)
        {
            var costo = CostoUnitario * p.Factor;
            p.PrecioMenor = Math.Round(costo * 1.6m, 2);
            p.PrecioMayor = Math.Round(costo * 1.35m, 2);
            if (p.CantidadMayor == 0) p.CantidadMayor = p.Factor == 1 ? 50 : 5;
        }
        Error = "";
    }

    public async Task<bool> GuardarAsync()
    {
        Error = "";
        var producto = new Producto
        {
            Id = Id, Codigo = Codigo, Nombre = Nombre, Descripcion = Descripcion, CategoriaId = Categoria?.Id ?? 0,
            Medida = Medida, Color = Color, Material = Material, Grosor = Grosor,
            StockUnidades = EsNuevo ? StockInicial : StockActual, StockMinimo = StockMinimo,
            CostoUnitario = CostoUnitario, Activo = Activo,
            Presentaciones = Presentaciones.Select(p => p.ARegistro()).ToList()
        };
        var r = await productos.GuardarAsync(producto, RutaImagenNueva, QuitarImagen);
        if (!r.Exito) { Error = r.Mensaje; return false; }
        App.Notificador.Exito(r.Mensaje);
        return true;
    }
}
