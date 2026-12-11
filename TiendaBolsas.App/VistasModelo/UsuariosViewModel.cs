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

    [RelayCommand]
    private async Task EditarAsync(Usuario? u)
    {
        u ??= Seleccionado;
        if (u is not null && await Dialogos.EditarUsuarioAsync(u)) await CargarAsync();
    }
}
