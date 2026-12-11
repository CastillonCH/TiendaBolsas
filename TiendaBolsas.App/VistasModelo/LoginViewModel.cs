using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class LoginViewModel(IAuthService auth, ISesion sesion, ICajaService cajas, IConfiguracionService config) : VistaModeloBase
{
    [ObservableProperty] private string _usuario = "";
    [ObservableProperty] private string _mensaje = "";
    [ObservableProperty] private string _nombreTienda = "Tienda de Bolsas";

    public event EventHandler? IngresoCorrecto;

    public override async Task CargarAsync()
    {
        var c = await config.ObtenerAsync();
        NombreTienda = string.IsNullOrWhiteSpace(c.NombreComercial) ? c.RazonSocial : c.NombreComercial;
    }

    [RelayCommand]
    private async Task IngresarAsync(string? password)
    {
        Mensaje = "";
        if (string.IsNullOrWhiteSpace(Usuario) || string.IsNullOrWhiteSpace(password))
        {
            Mensaje = "Ingresa tu usuario y contraseña.";
            return;
        }
        await Ejecutar(async () =>
        {
            var r = await auth.IniciarSesionAsync(Usuario, password);
            if (!r.Exito) { Mensaje = r.Mensaje; return; }
            sesion.Iniciar(r.Valor!);
            sesion.CajaActual = await cajas.CajaAbiertaAsync(r.Valor!.Id);
            IngresoCorrecto?.Invoke(this, EventArgs.Empty);
        });
    }
}
