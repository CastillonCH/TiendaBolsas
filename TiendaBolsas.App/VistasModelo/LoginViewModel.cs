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
    private static readonly string[] PasswordsDeFabrica = ["admin123", "venta123"];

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
        if (string.IsNullOrWhiteSpace(Usuario) || string.IsNullOrEmpty(password))
        {
            Mensaje = "Ingresa tu usuario y contraseña.";
            return;
        }
        await Ejecutar(async () =>
        {
            // El bloqueo tras 5 intentos lo controla el servicio y se guarda en la base de datos.
            var r = await auth.IniciarSesionAsync(Usuario, password);
            if (!r.Exito) { Mensaje = r.Mensaje; return; }

            // Contraseña temporal asignada por el administrador (o de fábrica): se cambia antes de entrar.
            var debeCambiar = r.Valor!.DebeCambiarPassword || (!App.ModoDemo && PasswordsDeFabrica.Contains(password));
            if (debeCambiar)
            {
                var nueva = Dialogos.PedirNuevaPassword("Estás usando una contraseña temporal. Crea una propia para continuar.");
                if (nueva is null) { Mensaje = "Debes cambiar la contraseña para poder ingresar."; return; }
                var cambio = await auth.CambiarPasswordAsync(r.Valor.Id, password, nueva);
                if (!cambio.Exito) { Mensaje = cambio.Mensaje; return; }
            }

            await EntrarAsync(r.Valor);
        });
    }

    /// <summary>"¿Olvidaste tu contraseña?": recuperación con la clave del administrador.</summary>
    public async Task RecuperarAsync()
    {
        Mensaje = "";
        if (await Dialogos.RecuperarPasswordAsync(Usuario)) Mensaje = "";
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
            if (!login.Exito) { Mensaje = login.Mensaje; return; }
            // Clave de recuperación: única forma de recuperar la cuenta si se olvida la contraseña.
            var clave = await auth.GenerarClaveRecuperacionAsync(login.Valor!.Id);
            if (clave.Exito) Dialogos.MostrarClaveRecuperacion(clave.Valor!, login.Valor.Login);
            await EntrarAsync(login.Valor);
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
}
