using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class ConfiguracionViewModel(
    IConfiguracionService configuracion,
    IBackupService backup,
    IAuthService auth,
    IFacturadorFactory facturadores,
    IRutasApp rutas,
    ISesion sesion,
    INotificador notificador) : VistaModeloBase
{
    [ObservableProperty] private Configuracion? _config;
    [ObservableProperty] private System.Windows.Media.ImageSource? _logoVista;
    [ObservableProperty] private bool _tieneLogo;
    public ObservableCollection<Serie> Series { get; } = [];
    public ObservableCollection<string> Impresoras { get; } = [];
    public RegimenTributario[] Regimenes { get; } = Enum.GetValues<RegimenTributario>();
    public ModoFacturacion[] Modos { get; } = Enum.GetValues<ModoFacturacion>();
    public string CarpetaDatos => rutas.CarpetaDatos;
    public int[] AnchosTicket { get; } = [80, 58];
    public string Version => App.Version;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        Config = await configuracion.ObtenerAsync();
        LogoVista = Logo.Obtener();
        TieneLogo = Logo.EsPersonalizado;
        Series.Clear();
        foreach (var s in await configuracion.SeriesAsync()) Series.Add(s);
        Impresoras.Clear();
        foreach (var i in TicketService.Impresoras()) Impresoras.Add(i);
    });

    [RelayCommand]
    private async Task GuardarAsync()
    {
        if (Config is null) return;
        await Ejecutar(async () =>
        {
            var r = await configuracion.GuardarAsync(Config);
            if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }
            var rs = await configuracion.GuardarSeriesAsync(Series);
            if (!rs.Exito) { Dialogos.Error(rs.Mensaje); return; }
            notificador.Exito("Configuración guardada.");
            await CargarAsync();
            await (App.Principal?.RefrescarEncabezadoAsync() ?? Task.CompletedTask);
        });
    }

    [RelayCommand]
    private async Task ProbarConexionAsync()
    {
        if (Config is null) return;
        var r = await configuracion.GuardarAsync(Config);
        if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }
        var f = await facturadores.CrearAsync();
        Dialogos.Info("Facturación electrónica", $"Proveedor activo: {f.Nombre}.\n\n" +
            (Config.ModoFacturacion == ModoFacturacion.Simulado
                ? "Estás en modo de pruebas: los comprobantes se marcan como aceptados sin enviarse a SUNAT."
                : "Las boletas y facturas se enviarán al OSE/PSE con la ruta y token configurados. Haz una venta de prueba en su entorno demo."));
    }

    [RelayCommand]
    private async Task ElegirLogoAsync()
    {
        var ruta = Dialogos.AbrirImagen();
        if (ruta is null) return;
        try
        {
            Logo.Guardar(ruta);
            notificador.Exito("Logo actualizado. Se verá en el inicio de sesión, el menú, el ticket y el catálogo PDF.");
        }
        catch (Exception ex) { Dialogos.Error($"No se pudo usar esa imagen: {ex.Message}"); }
        LogoVista = Logo.Obtener();
        TieneLogo = Logo.EsPersonalizado;
        await (App.Principal?.RefrescarEncabezadoAsync() ?? Task.CompletedTask);
    }

    [RelayCommand]
    private async Task QuitarLogoAsync()
    {
        if (!Dialogos.Confirmar("Quitar logo", "¿Volver al logo por defecto del sistema?")) return;
        Logo.Quitar();
        LogoVista = Logo.Obtener();
        TieneLogo = false;
        await (App.Principal?.RefrescarEncabezadoAsync() ?? Task.CompletedTask);
    }

    [RelayCommand]
    private async Task RespaldarAsync()
    {
        var r = await backup.RealizarBackupAsync();
        if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
        await CargarAsync();
    }

    [RelayCommand]
    private async Task RestaurarAsync()
    {
        var ruta = Dialogos.AbrirArchivo("Respaldo del sistema|*.db", rutas.CarpetaBackups);
        if (ruta is null) return;
        if (!Dialogos.Confirmar("Restaurar respaldo",
                $"Se reemplazarán TODOS los datos actuales por los del respaldo \"{System.IO.Path.GetFileName(ruta)}\". Antes se guardará una copia de lo actual. ¿Continuar?",
                "Sí, restaurar")) return;
        var r = await backup.RestaurarAsync(ruta);
        if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }
        Dialogos.Info("Respaldo restaurado", r.Mensaje);
        App.Reiniciar();
    }

    [RelayCommand]
    private void ElegirCarpetaBackup()
    {
        if (Config is null) return;
        var carpeta = Dialogos.ElegirCarpeta();
        if (carpeta is null) return;
        Config.CarpetaBackup = carpeta;
        OnPropertyChanged(nameof(Config));
        var tmp = Config; Config = null; Config = tmp;
    }

    [RelayCommand]
    private void AbrirCarpetaDatos() => Process.Start(new ProcessStartInfo(rutas.CarpetaDatos) { UseShellExecute = true });

    [RelayCommand]
    private async Task CambiarPasswordAsync()
    {
        var datos = Dialogos.PedirCambioPassword();
        if (datos is null || sesion.UsuarioActual is null) return;
        var r = await auth.CambiarPasswordAsync(sesion.UsuarioActual.Id, datos.Value.Actual, datos.Value.Nueva);
        if (r.Exito) notificador.Exito(r.Mensaje); else Dialogos.Error(r.Mensaje);
    }
}
