using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

public class Sesion : ISesion
{
    public Usuario? UsuarioActual { get; private set; }
    public Caja? CajaActual { get; set; }
    public bool EsAdministrador => UsuarioActual?.Rol == RolUsuario.Administrador;
    public event EventHandler? CajaCambiada;

    public void Iniciar(Usuario usuario) => UsuarioActual = usuario;

    public void Cerrar()
    {
        UsuarioActual = null;
        CajaActual = null;
    }

    public void NotificarCajaCambiada() => CajaCambiada?.Invoke(this, EventArgs.Empty);

    internal int UsuarioIdRequerido => UsuarioActual?.Id ?? throw new InvalidOperationException("No hay sesión iniciada.");
}
