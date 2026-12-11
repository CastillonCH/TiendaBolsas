namespace TiendaBolsas.App.Servicios;

public enum TipoAviso { Exito, Error, Info }

public record Aviso(string Mensaje, TipoAviso Tipo);

/// <summary>Muestra avisos tipo "toast" en la ventana principal.</summary>
public interface INotificador
{
    event EventHandler<Aviso>? NuevoAviso;
    void Exito(string mensaje);
    void Error(string mensaje);
    void Info(string mensaje);
}

public class Notificador : INotificador
{
    public event EventHandler<Aviso>? NuevoAviso;
    public void Exito(string mensaje) => NuevoAviso?.Invoke(this, new Aviso(mensaje, TipoAviso.Exito));
    public void Error(string mensaje) => NuevoAviso?.Invoke(this, new Aviso(mensaje, TipoAviso.Error));
    public void Info(string mensaje) => NuevoAviso?.Invoke(this, new Aviso(mensaje, TipoAviso.Info));
}
