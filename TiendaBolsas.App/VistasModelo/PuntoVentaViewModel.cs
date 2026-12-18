using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.VistasModelo;

public partial class LineaCarrito : ObservableObject
{
    private bool _precioManual;

    public LineaCarrito(Producto producto, Presentacion presentacion, decimal cantidad = 1)
    {
        Producto = producto;
        Presentaciones = producto.Presentaciones;
        _presentacion = presentacion;
        _cantidad = cantidad;
        Recalcular();
    }

    public Producto Producto { get; }
    public IReadOnlyList<Presentacion> Presentaciones { get; }
    public event EventHandler? Cambio;

    [ObservableProperty] private Presentacion _presentacion;
    [ObservableProperty] private decimal _cantidad;
    [ObservableProperty] private decimal _precioUnitario;
    [ObservableProperty] private bool _esPrecioMayor;

    public decimal Subtotal => CalculadoraPrecios.Redondear(Cantidad * PrecioUnitario);
    public int UnidadesBase => (int)Math.Round(Cantidad * Presentacion.Factor);
    public bool SinStock => UnidadesBase > Producto.StockUnidades;
    public string Descripcion => Presentacion.Factor == 1 ? Producto.Nombre : $"{Producto.Nombre} - {Presentacion.Nombre}";
    public string AyudaPrecio => Presentacion.CantidadMayor > 0 && Presentacion.PrecioMayor > 0
        ? $"x mayor desde {Presentacion.CantidadMayor}: S/ {Presentacion.PrecioMayor:N2}" : "";

    partial void OnPresentacionChanged(Presentacion value)
    {
        _precioManual = false;
        Recalcular();
    }

    partial void OnCantidadChanged(decimal value)
    {
        if (value < 0) { Cantidad = 0; return; }
        Recalcular();
    }

    partial void OnPrecioUnitarioChanged(decimal value)
    {
        OnPropertyChanged(nameof(Subtotal));
        Cambio?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>El vendedor puede negociar el precio: deja de recalcularse automáticamente.</summary>
    public void FijarPrecioManual(decimal precio)
    {
        _precioManual = true;
        PrecioUnitario = precio;
    }

    private void Recalcular()
    {
        if (!_precioManual) PrecioUnitario = CalculadoraPrecios.PrecioSegunCantidad(Presentacion, Cantidad);
        EsPrecioMayor = !_precioManual && CalculadoraPrecios.EsPrecioMayor(Presentacion, Cantidad);
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(UnidadesBase));
        OnPropertyChanged(nameof(SinStock));
        OnPropertyChanged(nameof(Descripcion));
        OnPropertyChanged(nameof(AyudaPrecio));
        Cambio?.Invoke(this, EventArgs.Empty);
    }
}

public partial class PuntoVentaViewModel(
    IProductoService productos,
    ICategoriaService categorias,
    IClienteService clientes,
    IVentaService ventas,
    IConfiguracionService configuracion,
    IFacturacionService facturacion,
    ISesion sesion,
    INotificador notificador) : VistaModeloBase
{
    private List<Producto> _todos = [];
    private Configuracion? _config;

    public ObservableCollection<Producto> Productos { get; } = [];
    public ObservableCollection<Categoria> Categorias { get; } = [];
    public ObservableCollection<LineaCarrito> Carrito { get; } = [];

    [ObservableProperty] private string _busqueda = "";
    [ObservableProperty] private Categoria? _categoriaSeleccionada;
    [ObservableProperty] private Cliente? _cliente;
    [ObservableProperty] private TipoComprobante _tipoComprobante = TipoComprobante.Boleta;
    [ObservableProperty] private decimal _total;
    [ObservableProperty] private decimal _igv;
    [ObservableProperty] private decimal _opGravada;
    [ObservableProperty] private int _cantidadItems;
    [ObservableProperty] private bool _puedeFactura = true;
    [ObservableProperty] private bool _puedeBoleta = true;
    [ObservableProperty] private bool _enModoPrueba;
    [ObservableProperty] private string? _motivoSinBoleta;
    [ObservableProperty] private VentaExito? _ventaExitosa;
    [ObservableProperty] private bool _cajaAbierta;
    [ObservableProperty] private string _documentoRapido = "";
    [ObservableProperty] private LineaCarrito? _lineaSeleccionada;

    public bool AfectoIgv => _config?.AfectoIgv ?? true;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        _config = await configuracion.ObtenerAsync();
        PuedeFactura = _config.PuedeEmitirFactura;
        PuedeBoleta = _config.EmiteElectronicos;
        EnModoPrueba = _config.ModoFacturacion == ModoFacturacion.Simulado;
        MotivoSinBoleta = PuedeBoleta ? null : "Activa la facturación electrónica en Configuración para emitir boletas y facturas.";
        if (!PuedeBoleta) TipoComprobante = TipoComprobante.NotaVenta;
        else if (!PuedeFactura && TipoComprobante == TipoComprobante.Factura) TipoComprobante = TipoComprobante.Boleta;
        OnPropertyChanged(nameof(AfectoIgv));
        CajaAbierta = sesion.CajaActual is not null;

        _todos = await productos.ListarAsync();
        var cats = await categorias.ListarAsync();
        var seleccion = CategoriaSeleccionada?.Id ?? 0;
        Categorias.Clear();
        Categorias.Add(new Categoria { Id = 0, Nombre = "Todos" });
        foreach (var c in cats) Categorias.Add(c);
        CategoriaSeleccionada = Categorias.FirstOrDefault(c => c.Id == seleccion) ?? Categorias[0];
        Cliente ??= await clientes.ObtenerAsync(Cliente.ClienteVariosId);

        // Refresca stock de las líneas del carrito
        foreach (var l in Carrito) l.Producto.StockUnidades = _todos.FirstOrDefault(p => p.Id == l.Producto.Id)?.StockUnidades ?? 0;
        Filtrar();
    });

    partial void OnBusquedaChanged(string value) => Filtrar();
    partial void OnCategoriaSeleccionadaChanged(Categoria? value) => Filtrar();
    partial void OnTipoComprobanteChanged(TipoComprobante value) => RecalcularTotales();

    private void Filtrar()
    {
        IEnumerable<Producto> q = _todos;
        if (CategoriaSeleccionada is { Id: > 0 } cat) q = q.Where(p => p.CategoriaId == cat.Id);
        if (!string.IsNullOrWhiteSpace(Busqueda))
        {
            var codigo = Busqueda.Trim();
            q = q.Where(p => Texto.Coincide(Busqueda, p.Nombre, p.Codigo, p.Medida, p.Color, p.Material, p.Categoria?.Nombre)
                             || p.Presentaciones.Any(x => x.CodigoBarras == codigo));
        }
        Productos.Clear();
        foreach (var p in q) Productos.Add(p);
    }

    /// <summary>Enter en el buscador: si coincide un código o código de barras, se agrega directo.</summary>
    [RelayCommand]
    private void BuscarCodigo()
    {
        var texto = Busqueda.Trim();
        if (texto.Length == 0) return;
        var porBarras = _todos.SelectMany(p => p.Presentaciones.Select(pr => (p, pr))).FirstOrDefault(x => x.pr.CodigoBarras == texto);
        if (porBarras.p is not null) { Agregar(porBarras.p, porBarras.pr); Busqueda = ""; return; }
        var porCodigo = _todos.FirstOrDefault(p => p.Codigo.Equals(texto, StringComparison.OrdinalIgnoreCase));
        if (porCodigo is not null) { AgregarProducto(porCodigo); Busqueda = ""; return; }
        if (Productos.Count == 1) { AgregarProducto(Productos[0]); Busqueda = ""; }
    }

    [RelayCommand]
    private void AgregarProducto(Producto? p)
    {
        if (p is null) return;
        var pres = p.Presentaciones.OrderBy(x => x.Factor).FirstOrDefault();
        if (pres is null) { notificador.Error("El producto no tiene presentaciones con precio."); return; }
        Agregar(p, pres);
    }

    [RelayCommand]
    private void AgregarPresentacion(Presentacion? pr)
    {
        var p = _todos.FirstOrDefault(x => x.Id == pr?.ProductoId);
        if (p is not null && pr is not null) Agregar(p, pr);
    }

    private void Agregar(Producto p, Presentacion pr)
    {
        var existente = Carrito.FirstOrDefault(l => l.Producto.Id == p.Id && l.Presentacion.Id == pr.Id);
        if (existente is not null)
        {
            existente.Cantidad += 1;
            LineaSeleccionada = existente;
        }
        else
        {
            var linea = new LineaCarrito(p, pr);
            linea.Cambio += (_, _) => RecalcularTotales();
            Carrito.Add(linea);
            LineaSeleccionada = linea;
        }
        if (p.StockUnidades < Carrito.Where(l => l.Producto.Id == p.Id).Sum(l => l.UnidadesBase))
            notificador.Error($"Atención: stock insuficiente de {p.Nombre} ({p.StockUnidades:N0} und).");
        RecalcularTotales();
    }

    [RelayCommand]
    private void Incrementar(LineaCarrito? l) { if (l is not null) l.Cantidad += 1; }

    [RelayCommand]
    private void Decrementar(LineaCarrito? l)
    {
        if (l is null) return;
        if (l.Cantidad > 1) l.Cantidad -= 1;
        else Quitar(l);
    }

    [RelayCommand]
    private void Quitar(LineaCarrito? l)
    {
        if (l is null) return;
        Carrito.Remove(l);
        RecalcularTotales();
    }

    [RelayCommand]
    private void CambiarPrecio(LineaCarrito? l)
    {
        if (l is null) return;
        var precio = Dialogos.PedirMonto("Cambiar precio", $"Nuevo precio unitario para {l.Descripcion}", l.PrecioUnitario);
        if (precio is > 0) l.FijarPrecioManual(precio.Value);
    }

    [RelayCommand]
    private void Limpiar()
    {
        if (Carrito.Count > 0 && !Dialogos.Confirmar("Vaciar carrito", "¿Quitar todos los productos del carrito?")) return;
        Carrito.Clear();
        RecalcularTotales();
    }

    [RelayCommand]
    private async Task ElegirClienteAsync()
    {
        var c = await Dialogos.SeleccionarClienteAsync();
        if (c is not null) Cliente = c;
    }

    [RelayCommand]
    private async Task ClienteVariosAsync() => Cliente = await clientes.ObtenerAsync(Cliente.ClienteVariosId);

    /// <summary>Escribe DNI/RUC y presiona Enter: busca el cliente o propone registrarlo.</summary>
    [RelayCommand]
    private async Task BuscarDocumentoAsync()
    {
        var doc = DocumentoRapido.Trim();
        if (doc.Length == 0) return;
        var c = await clientes.BuscarPorDocumentoAsync(doc);
        if (c is null)
        {
            var nuevo = new Cliente
            {
                NumeroDocumento = doc,
                TipoDocumento = doc.Length == 11 ? TipoDocumentoIdentidad.Ruc : TipoDocumentoIdentidad.Dni
            };
            c = await Dialogos.EditarClienteAsync(nuevo);
        }
        if (c is not null)
        {
            Cliente = c;
            DocumentoRapido = "";
            if (c.TipoDocumento == TipoDocumentoIdentidad.Ruc && PuedeFactura) TipoComprobante = TipoComprobante.Factura;
        }
    }

    private void RecalcularTotales()
    {
        Total = CalculadoraPrecios.Redondear(Carrito.Sum(l => l.Subtotal));
        CantidadItems = Carrito.Count;
        var t = CalculadoraImpuestos.Calcular(Total, AfectoIgv, _config?.PorcentajeIgv ?? 18);
        Igv = t.Igv;
        OpGravada = t.OpGravada + t.OpExonerada;
        CobrarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeCobrar() => Carrito.Count > 0 && Total > 0;

    private static string NombreComprobante(TipoComprobante tipo) => tipo switch
    {
        TipoComprobante.Boleta => "Boleta",
        TipoComprobante.Factura => "Factura",
        _ => "Nota de venta"
    };

    [RelayCommand(CanExecute = nameof(PuedeCobrar))]
    private async Task CobrarAsync()
    {
        if (sesion.CajaActual is null)
        {
            if (!Dialogos.Confirmar("Caja cerrada", "Para vender necesitas abrir la caja. ¿Abrirla ahora?")) return;
            await (App.Principal?.IrAAsync(typeof(CajaViewModel)) ?? Task.CompletedTask);
            return;
        }
        if (Cliente is null) return;
        if (Carrito.Any(l => l.Cantidad <= 0)) { Dialogos.Error("Hay productos con cantidad cero."); return; }

        var error = ReglasComprobante.Validar(TipoComprobante, Cliente, Total, _config!);
        if (error is not null)
        {
            Dialogos.Error(error);
            if (TipoComprobante != TipoComprobante.NotaVenta) await ElegirClienteAsync();
            return;
        }

        var pagos = Dialogos.Cobrar(Total, Cliente);
        if (pagos is null) return;

        await Ejecutar(async () =>
        {
            var request = new VentaRequest(Cliente.Id, TipoComprobante,
                Carrito.Select(l => new ItemVentaRequest(l.Producto.Id, l.Presentacion.Id, l.Cantidad, l.PrecioUnitario, l.Descripcion)).ToList(),
                pagos);
            var r = await ventas.RegistrarAsync(request);
            if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }

            Carrito.Clear();
            RecalcularTotales();
            notificador.Exito(r.Mensaje + (r.Valor!.Vuelto > 0 ? $"  Vuelto: S/ {r.Valor.Vuelto:N2}" : ""));

            VentaExitosa = new VentaExito(
                $"{NombreComprobante(r.Valor.TipoComprobante)} {r.Valor.NumeroCompleto}",
                $"S/ {r.Valor.Total:N2}",
                r.Valor.Vuelto > 0 ? $"Vuelto: S/ {r.Valor.Vuelto:N2}" : null);
            var envio = r.Valor.TipoComprobante != TipoComprobante.NotaVenta ? facturacion.ProcesarPendientesAsync() : Task.CompletedTask;
            await Task.WhenAll(envio, Task.Delay(App.ModoAutomatico ? 0 : 1400));
            VentaExitosa = null;

            var venta = await ventas.ObtenerAsync(r.Valor.Id);
            if (venta is not null) await Dialogos.MostrarTicketAsync(venta);

            Cliente = await clientes.ObtenerAsync(Cliente.ClienteVariosId);
            if (TipoComprobante == TipoComprobante.Factura) TipoComprobante = TipoComprobante.Boleta;
            _todos = await productos.ListarAsync();
            Filtrar();
            await (App.Principal?.ActualizarContadoresAsync() ?? Task.CompletedTask);
        });
    }
}

/// <summary>Datos de la animación de venta registrada.</summary>
public record VentaExito(string Titulo, string Total, string? Vuelto);
