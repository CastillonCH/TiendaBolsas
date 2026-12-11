using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using TiendaBolsas.App.Servicios;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class LoginViewModel(
    IAuthService auth,
    IUsuarioService usuarios,
    ISesion sesion,
    ICajaService cajas,
    IConfiguracionService config) : VistaModeloBase
{
    private const int MaxIntentos = 5;
    private const int SegundosBloqueo = 30;
    private static readonly string[] PasswordsDeFabrica = ["admin123", "venta123"];
    private int _fallidos;
    private DateTime _bloqueadoHasta;
    private DispatcherTimer? _cuentaRegresiva;

    [ObservableProperty] private string _usuario = "";
    [ObservableProperty] private string _mensaje = "";
    [ObservableProperty] private string _nombreTienda = "Tienda de Bolsas";
    [ObservableProperty] private ImageSource? _logo;
    [ObservableProperty] private bool _esPrimeraVez;
    [ObservableProperty] private bool _bloqueado;

    // Datos de la cuenta del administrador (solo la primera vez)
    [ObservableProperty] private string _nombreAdmin = "";
    [ObservableProperty] private string _usuarioAdmin = "";

    public event EventHandler? IngresoCorrecto;

    public override async Task CargarAsync()
    {
        var c = await config.ObtenerAsync();
        NombreTienda = string.IsNullOrWhiteSpace(c.NombreComercial) ? c.RazonSocial : c.NombreComercial;
        Logo = Servicios.Logo.Obtener();
        EsPrimeraVez = !await usuarios.HayUsuariosAsync();
    }

    public async Task IngresarAsync(string password)
    {
        Mensaje = "";
        if (Bloqueado) return;
        if (string.IsNullOrWhiteSpace(Usuario) || string.IsNullOrEmpty(password))
        {
            Mensaje = "Ingresa tu usuario y contraseña.";
            return;
        }
        await Ejecutar(async () =>
        {
            var r = await auth.IniciarSesionAsync(Usuario, password);
            if (!r.Exito)
            {
                _fallidos++;
                if (_fallidos >= MaxIntentos) Bloquear();
                else Mensaje = $"{r.Mensaje} Te quedan {MaxIntentos - _fallidos} intento(s).";
                return;
            }
            _fallidos = 0;

            // Contraseña de fábrica: obligatorio cambiarla antes de entrar (excepto en modo demostración).
            if (!App.ModoDemo && PasswordsDeFabrica.Contains(password))
            {
                var nueva = Dialogos.PedirNuevaPassword("Por seguridad, cambia la contraseña de fábrica antes de continuar.");
                if (nueva is null) { Mensaje = "Debes cambiar la contraseña para poder ingresar."; return; }
                var cambio = await auth.CambiarPasswordAsync(r.Valor!.Id, password, nueva);
                if (!cambio.Exito) { Mensaje = cambio.Mensaje; return; }
            }

            await EntrarAsync(r.Valor!);
        });
    }

    /// <summary>Primer uso del sistema: el dueño crea su propia cuenta (no hay usuarios ni contraseñas por defecto).</summary>
    public async Task CrearAdministradorAsync(string password, string repetir)
    {
        Mensaje = "";
        if (string.IsNullOrWhiteSpace(NombreAdmin) || string.IsNullOrWhiteSpace(UsuarioAdmin))
        {
            Mensaje = "Escribe tu nombre y el usuario con el que ingresarás.";
            return;
        }
        var error = ValidarPassword(password, repetir);
        if (error is not null) { Mensaje = error; return; }

        await Ejecutar(async () =>
        {
            var r = await usuarios.GuardarAsync(new Usuario { Nombre = NombreAdmin.Trim(), Login = UsuarioAdmin, Rol = RolUsuario.Administrador }, password);
            if (!r.Exito) { Mensaje = r.Mensaje; return; }
            var login = await auth.IniciarSesionAsync(UsuarioAdmin, password);
            if (login.Exito) await EntrarAsync(login.Valor!);
        });
    }

    public static string? ValidarPassword(string password, string repetir)
    {
        if (Core.Reglas.PasswordHasher.ValidarPolitica(password) is { } error) return error;
        if (password != repetir) return "Las contraseñas no coinciden.";
        return null;
    }

    private async Task EntrarAsync(Usuario u)
    {
        sesion.Iniciar(u);
        sesion.CajaActual = await cajas.CajaAbiertaAsync(u.Id);
        IngresoCorrecto?.Invoke(this, EventArgs.Empty);
    }

    private void Bloquear()
    {
        _bloqueadoHasta = DateTime.Now.AddSeconds(SegundosBloqueo);
        Bloqueado = true;
        _cuentaRegresiva = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _cuentaRegresiva.Tick += (_, _) =>
        {
            var faltan = (int)Math.Ceiling((_bloqueadoHasta - DateTime.Now).TotalSeconds);
            if (faltan <= 0)
            {
                _cuentaRegresiva!.Stop();
                Bloqueado = false;
                _fallidos = 0;
                Mensaje = "";
                return;
            }
            Mensaje = $"Demasiados intentos fallidos. Espera {faltan} s para volver a intentar.";
        };
        Mensaje = $"Demasiados intentos fallidos. Espera {SegundosBloqueo} s para volver a intentar.";
        _cuentaRegresiva.Start();
    }
}
