using CommunityToolkit.Mvvm.ComponentModel;
using TiendaBolsas.App.Servicios;

namespace TiendaBolsas.App.VistasModelo;

public abstract partial class VistaModeloBase : ObservableObject
{
    [ObservableProperty] private bool _ocupado;

    /// <summary>Se llama cada vez que se muestra la vista.</summary>
    public virtual Task CargarAsync() => Task.CompletedTask;

    protected static IDialogos Dialogos => App.Dialogos;

    /// <summary>Ejecuta una acción mostrando el indicador de carga y capturando errores inesperados.</summary>
    protected async Task Ejecutar(Func<Task> accion)
    {
        if (Ocupado) return;
        Ocupado = true;
        try { await accion(); }
        catch (Exception ex) { Dialogos.Error($"Ocurrió un error inesperado:\n{ex.GetBaseException().Message}"); }
        finally { Ocupado = false; }
    }
}
