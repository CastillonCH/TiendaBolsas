using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class ItemMenu(string titulo, string icono, Type tipoVistaModelo, bool soloAdmin = false) : ObservableObject
{
    public string Titulo { get; } = titulo;
    public string Icono { get; } = icono;
    public Type TipoVistaModelo { get; } = tipoVistaModelo;
    public bool SoloAdmin { get; } = soloAdmin;
    [ObservableProperty] private bool _seleccionado;
    [ObservableProperty] private int _contador;

    /// <summary>Se dispara al marcar la opción con mouse, teclado (flechas) o lector de pantalla.</summary>
    public event EventHandler? Elegido;
    partial void OnSeleccionadoChanged(bool value)
    {
        if (value) Elegido?.Invoke(this, EventArgs.Empty);
    }
}

public partial class MainViewModel : VistaModeloBase
{
    private readonly IServiceProvider _sp;
    private readonly ISesion _sesion;
    private readonly IFacturacionService _facturacion;
    private readonly IReporteService _reportes;
    private readonly IConfiguracionService _config;
    private readonly DispatcherTimer _reloj = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer _envio = new() { Interval = TimeSpan.FromSeconds(90) };
    private readonly Dictionary<Type, VistaModeloBase> _cache = new();
    private bool _navegando;

    public ObservableCollection<ItemMenu> Menu { get; } = [];

    [ObservableProperty] private VistaModeloBase? _vistaActual;
    [ObservableProperty] private string _nombreUsuario = "";
    [ObservableProperty] private string _rolUsuario = "";
    [ObservableProperty] private string _nombreTienda = "";
    [ObservableProperty] private string _estadoCaja = "";
    [ObservableProperty] private bool _cajaAbierta;
    [ObservableProperty] private string _fechaHora = "";
    [ObservableProperty] private Aviso? _aviso;
    [ObservableProperty] private string _modoFacturacion = "";
    [ObservableProperty] private Core.Enums.ModoFacturacion _modoActual = Core.Enums.ModoFacturacion.Desactivada;
    [ObservableProperty] private string _tituloActual = "";
    [ObservableProperty] private bool _menuCompacto;
    [ObservableProperty] private System.Windows.Media.ImageSource? _logo;
    [ObservableProperty] private string _iconoActual = "";

    public event EventHandler? SesionCerrada;

    public MainViewModel(IServiceProvider sp, ISesion sesion, IFacturacionService facturacion, IReporteService reportes,
        IConfiguracionService config, INotificador notificador)
    {
        _sp = sp;
        _sesion = sesion;
        _facturacion = facturacion;
        _reportes = reportes;
        _config = config;

        Menu.Add(new ItemMenu("Inicio", "", typeof(DashboardViewModel)));
        Menu.Add(new ItemMenu("Punto de venta", "", typeof(PuntoVentaViewModel)));
        Menu.Add(new ItemMenu("Catálogo", "", typeof(CatalogoViewModel)));
        Menu.Add(new ItemMenu("Inventario", "", typeof(InventarioViewModel)));
        Menu.Add(new ItemMenu("Compras", "", typeof(ComprasViewModel), true));
        Menu.Add(new ItemMenu("Clientes y créditos", "", typeof(ClientesViewModel)));
        Menu.Add(new ItemMenu("Caja", "", typeof(CajaViewModel)));
        Menu.Add(new ItemMenu("Comprobantes", "", typeof(ComprobantesViewModel)));
        Menu.Add(new ItemMenu("Reportes", "", typeof(ReportesViewModel), true));
        Menu.Add(new ItemMenu("Usuarios", "", typeof(UsuariosViewModel), true));
        Menu.Add(new ItemMenu("Configuración", "", typeof(ConfiguracionViewModel), true));
        if (!sesion.EsAdministrador)
            foreach (var m in Menu.Where(m => m.SoloAdmin).ToList()) Menu.Remove(m);
        foreach (var m in Menu)
        {
            var item = m;
            item.Elegido += async (_, _) => await NavegarAsync(item);
        }

        NombreUsuario = sesion.UsuarioActual?.Nombre ?? "";
        RolUsuario = sesion.UsuarioActual?.Rol == Core.Enums.RolUsuario.Administrador ? "Administrador" : "Vendedor";
        ActualizarCaja();
        sesion.CajaCambiada += (_, _) => ActualizarCaja();

        notificador.NuevoAviso += async (_, a) =>
        {
            Aviso = a;
            await Task.Delay(DuracionAviso(a));
            if (Aviso == a) Aviso = null;
        };

        _reloj.Tick += (_, _) => FechaHora = DateTime.Now.ToString("dddd dd 'de' MMMM · HH:mm");
        _reloj.Start();
        FechaHora = DateTime.Now.ToString("dddd dd 'de' MMMM · HH:mm");

        _envio.Tick += async (_, _) => await EnviarPendientesAsync();
        _envio.Start();
    }

    public static int DuracionAviso(Aviso a) => a.Tipo == TipoAviso.Error ? 6000 : 3500;

    [RelayCommand]
    private Task IrAFacturacionAsync() =>
        _sesion.EsAdministrador ? IrAAsync(typeof(ConfiguracionViewModel)) : Task.CompletedTask;

    public async Task RefrescarEncabezadoAsync()
    {
        var c = await _config.ObtenerAsync();
        NombreTienda = string.IsNullOrWhiteSpace(c.NombreComercial) ? c.RazonSocial : c.NombreComercial;
        ModoActual = c.ModoFacturacion;
        ModoFacturacion = c.ModoFacturacion switch
        {
            Core.Enums.ModoFacturacion.Nubefact => "SUNAT: emisión real",
            Core.Enums.ModoFacturacion.Simulado => "MODO PRUEBA: sin SUNAT",
            _ => "Solo notas de venta"
        };
        Logo = global::TiendaBolsas.App.Servicios.Logo.Obtener();
    }

    public override async Task CargarAsync()
    {
        await RefrescarEncabezadoAsync();
        var c = await _config.ObtenerAsync();
        if (!App.ModoDemo && _sesion.EsAdministrador && c.Ruc == Core.Reglas.ValidadorDocumento.RucPendiente)
        {
            await IrAAsync(typeof(ConfiguracionViewModel));
            Dialogos.Info("Bienvenido", "Antes de vender, completa los datos de tu empresa: RUC, razón social, nombre comercial y dirección. Aparecerán en tus boletas y en el ticket.");
        }
        else await NavegarAsync(Menu[0]);
        _ = EnviarPendientesAsync();
    }

    [RelayCommand]
    public async Task NavegarAsync(ItemMenu? item)
    {
        if (item is null || _navegando) return;
        _navegando = true;
        try
        {
            foreach (var m in Menu) m.Seleccionado = m == item;
        }
        finally { _navegando = false; }
        if (VistaActual is not null && VistaActual.GetType() == item.TipoVistaModelo && TituloActual == item.Titulo)
        {
            await VistaActual.CargarAsync();
            return;
        }
        if (!_cache.TryGetValue(item.TipoVistaModelo, out var vm))
        {
            vm = (VistaModeloBase)_sp.GetRequiredService(item.TipoVistaModelo);
            _cache[item.TipoVistaModelo] = vm;
        }
        TituloActual = item.Titulo;
        IconoActual = item.Icono;
        VistaActual = vm;
        await vm.CargarAsync();
        await ActualizarContadoresAsync();
    }

    public Task IrAAsync(Type tipoVistaModelo) => NavegarAsync(Menu.FirstOrDefault(m => m.TipoVistaModelo == tipoVistaModelo));

    [RelayCommand]
    private void CerrarSesion()
    {
        if (!Dialogos.Confirmar("Cerrar sesión", "¿Deseas cerrar tu sesión? La caja seguirá abierta.")) return;
        _envio.Stop();
        _reloj.Stop();
        _sesion.Cerrar();
        SesionCerrada?.Invoke(this, EventArgs.Empty);
    }

    public async Task ActualizarContadoresAsync()
    {
        try
        {
            var r = await _reportes.DashboardAsync();
            foreach (var m in Menu)
                m.Contador = m.TipoVistaModelo == typeof(ComprobantesViewModel) ? r.ComprobantesPendientes
                    : m.TipoVistaModelo == typeof(InventarioViewModel) ? r.ProductosStockBajo : 0;
        }
        catch { /* no crítico */ }
    }

    private async Task EnviarPendientesAsync()
    {
        try
        {
            if (await _facturacion.ProcesarPendientesAsync() > 0) await ActualizarContadoresAsync();
        }
        catch { /* se reintenta en el siguiente ciclo */ }
    }

    private void ActualizarCaja()
    {
        CajaAbierta = _sesion.CajaActual is not null;
        EstadoCaja = CajaAbierta ? $"Caja abierta desde {_sesion.CajaActual!.FechaApertura:HH:mm}" : "Caja cerrada";
    }
}
