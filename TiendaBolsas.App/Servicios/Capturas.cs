#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.App.Dialogos;
using TiendaBolsas.App.Vistas;
using TiendaBolsas.App.VistasModelo;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.Servicios;

/// <summary>
/// Modo de verificación: "TiendaBolsas.exe --datos-demo --capturas C:\carpeta".
/// Abre cada pantalla con datos de ejemplo y guarda una imagen PNG (sirve para la documentación del proyecto).
/// </summary>
public static class Capturas
{
    public static async Task GenerarAsync(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var sp = App.Servicios;
        var auth = sp.GetRequiredService<IAuthService>();
        var sesion = sp.GetRequiredService<ISesion>();

        // Login
        var loginVm = sp.GetRequiredService<LoginViewModel>();
        var login = new LoginWindow(loginVm);
        login.Show();
        await Esperar();
        Guardar(login, Path.Combine(carpeta, "00_login.png"));
        login.Close();

        var usuario = (await auth.IniciarSesionAsync("admin", "admin123")).Valor!;
        sesion.Iniciar(usuario);
        sesion.CajaActual = await sp.GetRequiredService<ICajaService>().CajaAbiertaAsync(usuario.Id)
                            ?? (await sp.GetRequiredService<ICajaService>().AbrirAsync(100)).Valor;

        await GenerarFotosDemoAsync(sp);
        await VentasDemoAsync(sp);

        var app = (App)Application.Current;
        var main = await app.MostrarPrincipalAsync();
        main.WindowState = WindowState.Normal;
        main.Width = 1440;
        main.Height = 900;
        await Esperar(800);

        var vm = App.Principal!;
        var n = 1;
        foreach (var item in vm.Menu.ToList())
        {
            await vm.NavegarAsync(item);
            await Esperar(900);
            Guardar(main, Path.Combine(carpeta, $"{n++:00}_{Nombre(item.Titulo)}.png"));
        }

        // Punto de venta con carrito
        await vm.IrAAsync(typeof(PuntoVentaViewModel));
        if (vm.VistaActual is PuntoVentaViewModel pos)
        {
            foreach (var p in pos.Productos.Take(3)) pos.AgregarProductoCommand.Execute(p);
            if (pos.Productos.Count > 1) pos.AgregarPresentacionCommand.Execute(pos.Productos[1].Presentaciones.Last());
            await Esperar(700);
            Guardar(main, Path.Combine(carpeta, "20_punto_de_venta_carrito.png"));

            var cobro = new CobroWindow(new CobroViewModel(pos.Total, pos.Cliente!));
            cobro.Show();
            await Esperar(600);
            Guardar(cobro, Path.Combine(carpeta, "21_cobro.png"));
            cobro.Close();

            pos.VentaExitosa = new VentaExito("Boleta B001-00000009", $"S/ {pos.Total:N2}", "Vuelto: S/ 1.72");
            await Esperar(1000);
            Guardar(main, Path.Combine(carpeta, "24_venta_registrada.png"));
            pos.VentaExitosa = null;
        }

        // Clave de recuperación (se muestra una sola vez al crear el administrador)
        var clave = new SecretoWindow("Tu clave de recuperación",
            "Si olvidas tu contraseña, esta clave te permite crear una nueva desde \"¿Olvidaste tu contraseña?\".",
            Core.Reglas.Claves.GenerarClaveRecuperacion(), "Usuario: admin", exigirConfirmacion: true);
        clave.Show();
        await Esperar(700);
        Guardar(clave, Path.Combine(carpeta, "25_clave_recuperacion.png"));
        clave.Hide();

        // Editor de producto
        var editorVm = sp.GetRequiredService<ProductoEditorViewModel>();
        await editorVm.CargarAsync(1);
        var editor = new ProductoEditorWindow(editorVm);
        editor.Show();
        await Esperar(700);
        Guardar(editor, Path.Combine(carpeta, "22_editor_producto.png"));
        editor.Close();

        // Ticket
        var ultima = (await sp.GetRequiredService<IReporteService>().UltimasVentasAsync(1)).FirstOrDefault();
        if (ultima is not null)
        {
            var venta = await sp.GetRequiredService<IVentaService>().ObtenerAsync(ultima.Id);
            var tickets = sp.GetRequiredService<TicketService>();
            var ticket = new TicketWindow(tickets, await tickets.ConstruirAsync(venta!), () => tickets.ConstruirAsync(venta!));
            ticket.Show();
            await Esperar(700);
            Guardar(ticket, Path.Combine(carpeta, "23_ticket.png"));
            ticket.Close();
        }

        // Pantalla pequeña (laptop 1366x768 con zoom 125 %)
        main.Width = 1100; main.Height = 640;
        await vm.IrAAsync(typeof(PuntoVentaViewModel));
        await Esperar(900);
        Guardar(main, Path.Combine(carpeta, "30_pantalla_pequena_pos.png"));
        await vm.IrAAsync(typeof(CatalogoViewModel));
        await Esperar(900);
        Guardar(main, Path.Combine(carpeta, "31_pantalla_pequena_catalogo.png"));

        // Catálogo PDF
        await sp.GetRequiredService<ICatalogoPdfService>().GenerarAsync(Path.Combine(carpeta, "catalogo.pdf"));
        main.Close();
    }

    private static async Task VentasDemoAsync(IServiceProvider sp)
    {
        var ventas = sp.GetRequiredService<IVentaService>();
        if ((await ventas.ListarAsync(DateTime.Today.AddDays(-30), DateTime.Today)).Count > 0) return;
        var productos = await sp.GetRequiredService<IProductoService>().ListarAsync();
        var rnd = new Random(7);
        for (var i = 0; i < 14; i++)
        {
            var items = productos.OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 4))
                .Select(p => { var pr = p.Presentaciones[rnd.Next(p.Presentaciones.Count)]; var c = rnd.Next(1, 6); return new ItemVentaRequest(p.Id, pr.Id, c, pr.PrecioMenor, p.Nombre + " - " + pr.Nombre); })
                .ToList();
            var total = items.Sum(x => x.Cantidad * x.PrecioUnitario);
            var tipo = i % 3 == 0 ? TipoComprobante.NotaVenta : TipoComprobante.Boleta;
            var medio = i % 4 == 0 ? MedioPago.Yape : MedioPago.Efectivo;
            await ventas.RegistrarAsync(new VentaRequest(1, tipo, items, [new PagoRequest(medio, Math.Ceiling(total))]));
        }
        await sp.GetRequiredService<IFacturacionService>().ProcesarPendientesAsync();
    }

    /// <summary>Dibuja ilustraciones simples de bolsas para mostrar el catálogo con imágenes.</summary>
    private static async Task GenerarFotosDemoAsync(IServiceProvider sp)
    {
        var productos = sp.GetRequiredService<IProductoService>();
        var lista = await productos.ListarAsync();
        if (lista.Any(p => p.Imagen is not null)) return;
        var colores = new[] { "#E0F2FE", "#FEF3C7", "#DCFCE7", "#FCE7F3", "#EDE9FE", "#F1F5F9" };
        var bolsas = new[] { "#FFFFFF", "#1E293B", "#C08457", "#93C5FD", "#86EFAC", "#F9A8D4" };
        var i = 0;
        foreach (var p in lista.Take(8))
        {
            var ruta = Path.Combine(Path.GetTempPath(), $"demo_{p.Codigo}.png");
            DibujarBolsa(ruta, colores[i % colores.Length], bolsas[(p.CategoriaId - 1) % bolsas.Length]);
            var completo = await productos.ObtenerAsync(p.Id);
            await productos.GuardarAsync(completo!, ruta, false);
            i++;
        }
    }

    private static void DibujarBolsa(string ruta, string fondo, string bolsa)
    {
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var bf = (Color)ColorConverter.ConvertFromString(fondo);
            var bb = (Color)ColorConverter.ConvertFromString(bolsa);
            dc.DrawRectangle(new LinearGradientBrush(bf, Colors.White, 90), null, new Rect(0, 0, 400, 400));
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null, new Point(200, 335), 120, 14);
            var cuerpo = new RectangleGeometry(new Rect(95, 130, 210, 200), 18, 18);
            dc.DrawGeometry(new SolidColorBrush(bb), new Pen(new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)), 3), cuerpo);
            var asa = new Pen(new SolidColorBrush(bb == Colors.White ? Color.FromRgb(203, 213, 225) : bb), 14) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawGeometry(null, asa, Geometry.Parse("M 140,135 C 140,60 260,60 260,135"));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), null, new Rect(115, 150, 26, 160));
        }
        var bmp = new RenderTargetBitmap(400, 400, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(dv);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(ruta);
        enc.Save(fs);
    }

    private static async Task Esperar(int ms = 500)
    {
        await Task.Delay(ms);
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    public static void GuardarVentana(Window w, string ruta) => Guardar(w, ruta);

    private static void Guardar(Window w, string ruta)
    {
        if (w.Content is not FrameworkElement raiz) return;
        raiz.UpdateLayout();
        var ancho = (int)Math.Max(1, raiz.ActualWidth);
        var alto = (int)Math.Max(1, raiz.ActualHeight);
        var bmp = new RenderTargetBitmap(ancho, alto, 96, 96, PixelFormats.Pbgra32);
        var fondo = new DrawingVisual();
        using (var dc = fondo.RenderOpen())
        {
            dc.DrawRectangle(w.AllowsTransparency ? Brushes.Transparent : (w.Background ?? Brushes.White), null, new Rect(0, 0, ancho, alto));
            dc.DrawRectangle(new VisualBrush(raiz), null, new Rect(0, 0, ancho, alto));
        }
        bmp.Render(fondo);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(ruta);
        enc.Save(fs);
    }

    private static string Nombre(string titulo) =>
        new string(titulo.ToLowerInvariant().Replace(' ', '_').Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray())
            .Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u");
}
#endif
