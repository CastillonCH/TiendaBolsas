using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.VistasModelo;

public partial class UsuariosViewModel(IUsuarioService usuarios) : VistaModeloBase
{
    public ObservableCollection<Usuario> Usuarios { get; } = [];
    [ObservableProperty] private Usuario? _seleccionado;

    public override Task CargarAsync() => Ejecutar(async () =>
    {
        Usuarios.Clear();
        foreach (var u in await usuarios.ListarAsync()) Usuarios.Add(u);
    });

    [RelayCommand]
    private async Task NuevoAsync()
    {
        if (await Dialogos.EditarUsuarioAsync(new Usuario())) await CargarAsync();
    }

    /// <summary>Para el vendedor (o administrador) que olvidó su contraseña.</summary>
    [RelayCommand]
    private async Task RestablecerAsync()
    {
        if (Seleccionado is not { } u) { Dialogos.Error("Selecciona un usuario de la lista."); return; }
        if (!Dialogos.Confirmar("Restablecer contraseña",
                $"Se asignará una contraseña temporal a {u.Nombre}. Su contraseña actual dejará de funcionar y deberá crear una nueva al ingresar.",
                "Sí, restablecer")) return;
        var r = await usuarios.RestablecerPasswordAsync(u.Id);
        if (!r.Exito) { Dialogos.Error(r.Mensaje); return; }
        Dialogos.MostrarPasswordTemporal(u.Nombre, u.Login, r.Valor!);
        await CargarAsync();
    }

    [RelayCommand]
    private async Task EditarAsync(Usuario? u)
    {
        u ??= Seleccionado;
        if (u is not null && await Dialogos.EditarUsuarioAsync(u)) await CargarAsync();
    }
}
