using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.App.Vistas;
using TiendaBolsas.App.VistasModelo;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Data;
using TiendaBolsas.Data.Servicios;
using TiendaBolsas.Sunat;

namespace TiendaBolsas.App;

public partial class App : Application
{
    public static IServiceProvider Servicios { get; private set; } = null!;
    public static IDialogos Dialogos => Servicios.GetRequiredService<IDialogos>();
    public static INotificador Notificador => Servicios.GetRequiredService<INotificador>();
    public static MainViewModel? Principal { get; private set; }
    /// <summary>Base de datos temporal con usuarios y ventas de ejemplo (--datos-demo).</summary>
    public static bool ModoDemo { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var cultura = new CultureInfo("es-PE");
        CultureInfo.DefaultThreadCurrentCulture = cultura;
        CultureInfo.DefaultThreadCurrentUICulture = cultura;
        Thread.CurrentThread.CurrentCulture = cultura;
        Thread.CurrentThread.CurrentUICulture = cultura;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(cultura.IetfLanguageTag)));

        DispatcherUnhandledException += AlErrorNoControlado;

        ModoDemo = e.Args.Contains("--datos-demo");
        // --carpeta-datos <ruta> permite llevar el sistema en una USB o separar varias tiendas en la misma PC.
        var iCarpeta = Array.IndexOf(e.Args, "--carpeta-datos");
        var carpeta = iCarpeta >= 0 && e.Args.Length > iCarpeta + 1 ? e.Args[iCarpeta + 1]
            : ModoDemo ? Path.Combine(Path.GetTempPath(), "TiendaBolsasDemo") : null;
        var rutas = new RutasApp(carpeta);
        Servicios = ConfigurarServicios(rutas, e.Args.Contains("--prueba-completa"));

        try
        {
            await DbInicializador.InicializarAsync(Servicios.GetRequiredService<IDbContextFactory<AppDbContext>>(), datosDemo: true, usuariosDemo: ModoDemo);
            _ = Servicios.GetRequiredService<IBackupService>().RespaldoAutomaticoSiCorrespondeAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No se pudo abrir la base de datos:\n{ex.Message}", "Tienda de Bolsas", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var indiceCapturas = Array.IndexOf(e.Args, "--capturas");
        if (indiceCapturas >= 0 && e.Args.Length > indiceCapturas + 1)
        {
            await Capturas.GenerarAsync(e.Args[indiceCapturas + 1]);
            Shutdown(0);
            return;
        }

#if DEBUG
        var indicePrueba = Array.IndexOf(e.Args, "--prueba-completa");
        if (indicePrueba >= 0 && e.Args.Contains("--datos-demo") && e.Args.Length > indicePrueba + 1)
        {
            await PruebaCompleta.EjecutarAsync(e.Args[indicePrueba + 1]);
            Shutdown(0);
            return;
        }
        // Modo demostración (solo en Debug y con base de datos temporal): entra directo como administrador
        // para presentar o probar el sistema sin tocar los datos reales.
        if (e.Args.Contains("--datos-demo") && e.Args.Contains("--entrar"))
        {
            var sesion = Servicios.GetRequiredService<ISesion>();
            var admin = await Servicios.GetRequiredService<IUsuarioService>().ListarAsync();
            sesion.Iniciar(admin.First(u => u.Rol == Core.Enums.RolUsuario.Administrador && u.Activo));
            sesion.CajaActual = await Servicios.GetRequiredService<ICajaService>().CajaAbiertaAsync(sesion.UsuarioActual!.Id);
            await MostrarPrincipalAsync();
            return;
        }
#endif
        MostrarLogin();
    }

    private static IServiceProvider ConfigurarServicios(IRutasApp rutas, bool guion = false)
    {
        var s = new ServiceCollection();
        s.AddSingleton(rutas);
        s.AddDbContextFactory<AppDbContext>(o => o.UseSqlite($"Data Source={rutas.BaseDatos}"));

        // Sesión y servicios de negocio
        s.AddSingleton<Sesion>();
        s.AddSingleton<ISesion>(sp => sp.GetRequiredService<Sesion>());
        s.AddSingleton<IAuthService, AuthService>();
        s.AddSingleton<IUsuarioService, UsuarioService>();
        s.AddSingleton<ICategoriaService, CategoriaService>();
        s.AddSingleton<IProductoService, ProductoService>();
        s.AddSingleton<IInventarioService, InventarioService>();
        s.AddSingleton<IClienteService, ClienteService>();
        s.AddSingleton<IProveedorService, ProveedorService>();
        s.AddSingleton<ICompraService, CompraService>();
        s.AddSingleton<IVentaService, VentaService>();
        s.AddSingleton<ICajaService, CajaService>();
        s.AddSingleton<IConfiguracionService, ConfiguracionService>();
        s.AddSingleton<IReporteService, ReporteService>();
        s.AddSingleton<ICatalogoPdfService, CatalogoPdfService>();
        s.AddSingleton<IFacturacionService, FacturacionService>();
        s.AddSingleton<IBackupService, BackupService>();
        s.AddSingleton<IFacturadorFactory, FacturadorFactory>();

        // Servicios de interfaz
        s.AddSingleton<INotificador, Notificador>();
#if DEBUG
        if (guion) s.AddSingleton<IDialogos, DialogosGuion>(); else
#endif
        s.AddSingleton<IDialogos, ServicioDialogos>();
        s.AddSingleton<TicketService>();

        // ViewModels
        s.AddTransient<LoginViewModel>();
        s.AddTransient<MainViewModel>();
        s.AddTransient<DashboardViewModel>();
        s.AddTransient<PuntoVentaViewModel>();
        s.AddTransient<CatalogoViewModel>();
        s.AddTransient<ProductoEditorViewModel>();
        s.AddTransient<InventarioViewModel>();
        s.AddTransient<ComprasViewModel>();
        s.AddTransient<ClientesViewModel>();
        s.AddTransient<CajaViewModel>();
        s.AddTransient<ComprobantesViewModel>();
        s.AddTransient<ReportesViewModel>();
        s.AddTransient<UsuariosViewModel>();
        s.AddTransient<ConfiguracionViewModel>();
        s.AddTransient<SeleccionarClienteViewModel>();
        return s.BuildServiceProvider();
    }

    public void MostrarLogin()
    {
        var vm = Servicios.GetRequiredService<LoginViewModel>();
        var login = new LoginWindow(vm);
        vm.IngresoCorrecto += async (_, _) =>
        {
            await MostrarPrincipalAsync();
            login.Close();
        };
        login.Closed += (_, _) => { if (Principal is null) Shutdown(); };
        MainWindow = login;
        login.Show();
    }

    public async Task<MainWindow> MostrarPrincipalAsync()
    {
        var vm = Servicios.GetRequiredService<MainViewModel>();
        Principal = vm;
        var ventana = new MainWindow(vm);
        vm.SesionCerrada += (_, _) =>
        {
            Principal = null;
            MostrarLogin();
            ventana.Close();
        };
        ventana.Closed += (_, _) => { if (Principal == vm) Shutdown(); };
        MainWindow = ventana;
        ventana.Show();
        await vm.CargarAsync();
        return ventana;
    }

    private void AlErrorNoControlado(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            var rutas = Servicios?.GetService<IRutasApp>();
            if (rutas is not null)
                File.AppendAllText(Path.Combine(rutas.CarpetaDatos, "errores.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}\n\n");
        }
        catch { /* sin log */ }
        MessageBox.Show($"Ocurrió un error inesperado:\n{e.Exception.GetBaseException().Message}", "Tienda de Bolsas",
            MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
