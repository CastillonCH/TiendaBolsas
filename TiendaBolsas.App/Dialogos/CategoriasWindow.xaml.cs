using System.Windows;
using TiendaBolsas.App.Ayudas;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.Dialogos;

public partial class CategoriasWindow : VentanaDialogo
{
    private readonly ICategoriaService _categorias;

    public static readonly (string Nombre, string Hex)[] Colores =
    [
        ("Verde azulado", "#14B8A6"), ("Azul", "#2563EB"), ("Verde", "#16A34A"), ("Ámbar", "#F59E0B"),
        ("Marrón kraft", "#B45309"), ("Rosado", "#DB2777"), ("Morado", "#7C3AED"), ("Gris oscuro", "#334155"), ("Rojo", "#DC2626")
    ];

    public CategoriasWindow(ICategoriaService categorias)
    {
        InitializeComponent();
        _categorias = categorias;
        Loaded += async (_, _) => await CargarAsync();
    }

    private async Task CargarAsync() => Lista.ItemsSource = await _categorias.ListarAsync();

    private async void Nueva_Click(object sender, RoutedEventArgs e) => await EditarAsync(new Categoria());

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is Categoria c) await EditarAsync(c);
    }

    private async Task EditarAsync(Categoria c)
    {
        var colorActual = Colores.FirstOrDefault(x => x.Hex == c.Color);
        var campos = new[]
        {
            new Campo("nombre", "Nombre", TipoCampo.Texto) { Valor = c.Nombre, Obligatorio = true },
            new Campo("color", "Color", TipoCampo.Opciones)
            {
                Opciones = Colores.Select(x => x.Nombre).ToList(),
                Valor = colorActual.Nombre ?? Colores[0].Nombre
            }
        };
        var f = new FormularioWindow(c.Id == 0 ? "Nueva categoría" : "Editar categoría", null, campos, async v =>
        {
            var nombreColor = v["color"] as string;
            var r = await _categorias.GuardarAsync(new Categoria
            {
                Id = c.Id, Nombre = (string)v["nombre"]!, Color = Colores.FirstOrDefault(x => x.Nombre == nombreColor).Hex ?? "#14B8A6"
            });
            return r.Exito ? null : r.Mensaje;
        }, ancho: 360) { Owner = this };
        if (f.ShowDialog() == true) await CargarAsync();
    }

    private async void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (Lista.SelectedItem is not Categoria c) return;
        if (!App.Dialogos.Confirmar("Eliminar categoría", $"¿Eliminar \"{c.Nombre}\"?")) return;
        var r = await _categorias.EliminarAsync(c.Id);
        if (!r.Exito) App.Dialogos.Error(r.Mensaje);
        await CargarAsync();
    }
}
