#if DEBUG
using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using TiendaBolsas.App.Dialogos;
using TiendaBolsas.App.VistasModelo;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.App.Servicios;

/// <summary>
/// Prueba de punta a punta: maneja el sistema como lo haría el dueño de la tienda, usando los mismos
/// ViewModels y comandos que los botones de la pantalla. Solo en Debug y con base de datos temporal:
/// TiendaBolsas.exe --datos-demo --prueba-completa C:\carpeta
/// Las ventanas emergentes se responden con un "guion" (lo que haría la persona) y se fotografían.
/// </summary>
public static class PruebaCompleta
{
    private static readonly List<string> Log = [];
    private static int _ok, _fallos;

    private static void Ver(bool condicion, string paso)
    {
        if (condicion) _ok++; else _fallos++;
        Log.Add($"{(condicion ? "OK   " : "FALLO")} {paso}");
    }

    public static async Task EjecutarAsync(string carpeta)
    {
        Directory.CreateDirectory(carpeta);
        var sp = App.Servicios;
        var guion = (DialogosGuion)sp.GetRequiredService<IDialogos>();
        guion.Carpeta = carpeta;
        try
        {
            await Escenario(sp, guion, carpeta);
        }
        catch (Exception ex)
        {
            _fallos++;
            Log.Add($"FALLO excepción: {ex}");
        }
        Log.Add("");
        Log.Add($"Resultado: {_ok} correctos, {_fallos} con fallo. Avisos de error mostrados al usuario: {guion.Errores.Count}");
        foreach (var e in guion.Errores) Log.Add($"  aviso: {e}");
        await File.WriteAllLinesAsync(Path.Combine(carpeta, "resultado.txt"), Log);
        foreach (Window w in Application.Current.Windows.OfType<Window>().ToList()) w.Close();
    }

    private static async Task Escenario(IServiceProvider sp, DialogosGuion guion, string carpeta)
    {
        var sesion = sp.GetRequiredService<ISesion>();
        var usuarios = await sp.GetRequiredService<IUsuarioService>().ListarAsync();
        sesion.Iniciar(usuarios.First(u => u.Login == "admin"));
        var app = (App)Application.Current;
        var main = await app.MostrarPrincipalAsync();
        main.WindowState = WindowState.Normal; main.Width = 1440; main.Height = 900;
        var vm = App.Principal!;
        await Pausa();

        // 1. Abrir caja
        await vm.IrAAsync(typeof(CajaViewModel));
        var caja = (CajaViewModel)vm.VistaActual!;
        caja.MontoApertura = 50;
        await caja.AbrirCommand.ExecuteAsync(null);
        Ver(sesion.CajaActual is not null, "Abrir caja con S/ 50");

        // 2. Nuevo producto con foto (Catálogo → Nuevo producto)
        await vm.IrAAsync(typeof(CatalogoViewModel));
        var catalogo = (CatalogoViewModel)vm.VistaActual!;
        var antes = catalogo.TotalProductos;
        guion.AlEditarProducto = async editor =>
        {
            Ver(editor.Codigo == "P0013", $"El código se sugiere solo ({editor.Codigo})");
            Ver(editor.Presentaciones.Count == 2, "Trae 'Unidad' y 'Ciento' listas para llenar");
            editor.Nombre = "Bolsa de regalo mediana";
            editor.Categoria = editor.Categorias.First(c => c.Nombre.Contains("kraft"));
            editor.Medida = "25x35 cm"; editor.Color = "Rojo"; editor.Material = "Papel couché";
            editor.StockInicial = 300; editor.StockMinimo = 50; editor.CostoUnitario = 0.80m;

            // La persona se olvida de poner precios y pulsa Guardar
            Ver(!await editor.GuardarAsync() && editor.Error.Contains("precio"), $"Sin precios no deja guardar: \"{editor.Error}\"");

            editor.RutaImagenNueva = Path.Combine(Path.GetTempPath(), "foto_bolsa_prueba.png"); // = botón "Elegir foto"
            var unidad = editor.Presentaciones[0];
            unidad.PrecioMenor = 1.50m; unidad.CantidadMayor = 12; unidad.PrecioMayor = 1.20m;
            var docena = editor.Presentaciones[1];
            docena.Nombre = "Docena"; docena.Factor = 12; docena.PrecioMenor = 15m; docena.CantidadMayor = 5; docena.PrecioMayor = 13m;

            var w = new ProductoEditorWindow(editor);
            w.Show(); await Pausa(700);
            Capturas.GuardarVentana(w, Path.Combine(carpeta, "01_nuevo_producto_lleno.png"));
            w.Close();
            var guardado = await editor.GuardarAsync();
            Ver(guardado, "Guardar producto nuevo con foto");
            return guardado;
        };
        await catalogo.NuevoCommand.ExecuteAsync(null);
        Ver(catalogo.TotalProductos == antes + 1, $"El catálogo muestra un producto más ({catalogo.TotalProductos})");
        var nuevo = catalogo.Productos.FirstOrDefault(p => p.Nombre == "Bolsa de regalo mediana");
        var rutaFoto = nuevo is null ? null : sp.GetRequiredService<IProductoService>().RutaImagen(nuevo.Imagen);
        Ver(rutaFoto is not null && File.Exists(rutaFoto), "La foto se copió a la carpeta de la aplicación");
        Ver(nuevo?.StockUnidades == 300, "Stock inicial 300");
        catalogo.Busqueda = "regalo";
        await Pausa(700);
        Capturas.GuardarVentana(main, Path.Combine(carpeta, "02_catalogo_con_el_producto.png"));
        catalogo.Busqueda = "";

        // 3. Venderlo por mayor con boleta y Yape
        await vm.IrAAsync(typeof(PuntoVentaViewModel));
        var pos = (PuntoVentaViewModel)vm.VistaActual!;
        pos.Busqueda = "regalo";
        Ver(pos.Productos.Count == 1, "En el punto de venta aparece al buscar 'regalo'");
        var prodPos = pos.Productos[0];
        pos.AgregarPresentacionCommand.Execute(prodPos.Presentaciones.First(p => p.Factor == 1));
        var linea = pos.Carrito[0];
        Ver(linea.PrecioUnitario == 1.50m, "1 unidad cuesta S/ 1.50 (precio menor)");
        linea.Cantidad = 12;
        Ver(linea.PrecioUnitario == 1.20m && linea.EsPrecioMayor, "Con 12 unidades cambia solo a S/ 1.20 (por mayor)");
        Ver(pos.Total == 14.40m, $"Total S/ 14.40 (fue {pos.Total})");
        pos.TipoComprobante = TipoComprobante.Boleta;
        await Pausa(600);
        Capturas.GuardarVentana(main, Path.Combine(carpeta, "03_venta_por_mayor.png"));
        guion.PagoSiguiente = t => [new PagoRequest(MedioPago.Yape, t, "123456")];
        await pos.CobrarCommand.ExecuteAsync(null);
        Ver(pos.Carrito.Count == 0, "Al cobrar se limpia el carrito");
        Ver(guion.TicketsMostrados == 1, "Se muestra el ticket para imprimir");
        var ventas = sp.GetRequiredService<IVentaService>();
        var lista = await ventas.ListarAsync(DateTime.Today, DateTime.Today);
        var boleta = lista.First();
        Ver(boleta.NumeroCompleto == "B001-00000001", $"Boleta numerada {boleta.NumeroCompleto}");
        Ver(boleta.Comprobante?.Estado == EstadoComprobante.Aceptado, "Boleta aceptada (modo prueba SUNAT)");
        var prod = await sp.GetRequiredService<IProductoService>().ObtenerAsync(nuevo!.Id);
        Ver(prod!.StockUnidades == 288, $"Stock baja a 288 ({prod.StockUnidades})");

        // 4. Venta al crédito a un cliente nuevo que da su DNI
        pos.DocumentoRapido = "71234567";
        guion.AlEditarCliente = c => { c.Nombre = "Bodega San Martín"; c.Telefono = "912345678"; c.LimiteCredito = 200; return c; };
        await pos.BuscarDocumentoCommand.ExecuteAsync(null);
        Ver(pos.Cliente?.NumeroDocumento == "71234567", "DNI desconocido → se registra el cliente y queda elegido");
        pos.AgregarPresentacionCommand.Execute(prodPos.Presentaciones.First(p => p.Nombre == "Docena"));
        pos.TipoComprobante = TipoComprobante.NotaVenta;
        guion.PagoSiguiente = t => [new PagoRequest(MedioPago.Credito, t)];
        await pos.CobrarCommand.ExecuteAsync(null);
        var cliente = await sp.GetRequiredService<IClienteService>().BuscarPorDocumentoAsync("71234567");
        Ver(cliente?.SaldoDeuda == 15m, $"El cliente queda debiendo S/ 15.00 ({cliente?.SaldoDeuda})");

        // 5. El cliente regresa y paga S/ 10 en efectivo
        await vm.IrAAsync(typeof(ClientesViewModel));
        var clientes = (ClientesViewModel)vm.VistaActual!;
        clientes.Seleccionado = clientes.Clientes.First(c => c.Id == cliente!.Id);
        guion.AbonoSiguiente = (10m, MedioPago.Efectivo, "Pago parcial");
        await clientes.AbonarCommand.ExecuteAsync(null);
        cliente = await sp.GetRequiredService<IClienteService>().ObtenerAsync(cliente!.Id);
        Ver(cliente?.SaldoDeuda == 5m, $"Después del abono debe S/ 5.00 ({cliente?.SaldoDeuda})");
        await Pausa(500);
        Capturas.GuardarVentana(main, Path.Combine(carpeta, "04_cliente_con_credito.png"));

        // 6. Llega mercadería: 2 docenas a S/ 9.00
        await vm.IrAAsync(typeof(ComprasViewModel));
        var compras = (ComprasViewModel)vm.VistaActual!;
        compras.ProductoElegido = compras.Productos.First(p => p.Id == nuevo.Id);
        var lc = compras.Lineas[0];
        lc.Presentacion = lc.Producto.Presentaciones.First(p => p.Nombre == "Docena");
        lc.Cantidad = 2; lc.Costo = 9m;
        await compras.RegistrarCommand.ExecuteAsync(null);
        prod = await sp.GetRequiredService<IProductoService>().ObtenerAsync(nuevo.Id);
        Ver(prod!.StockUnidades == 288 - 12 + 24, $"Compra suma 24 und al stock ({prod.StockUnidades})");

        // 7. Se rompieron 3 bolsas
        guion.AjusteSiguiente = (TipoMovimientoStock.Merma, 3, "Bolsas rotas");
        await vm.IrAAsync(typeof(InventarioViewModel));
        var inv = (InventarioViewModel)vm.VistaActual!;
        await inv.AjustarCommand.ExecuteAsync(prod);
        prod = await sp.GetRequiredService<IProductoService>().ObtenerAsync(nuevo.Id);
        Ver(prod!.StockUnidades == 297, $"Merma de 3 → stock 297 ({prod.StockUnidades})");
        inv.Seleccionado = inv.Productos.First(p => p.Id == nuevo.Id);
        await Pausa(600);
        Ver(inv.Kardex.Count >= 5, $"Kardex con todos los movimientos ({inv.Kardex.Count})");
        Capturas.GuardarVentana(main, Path.Combine(carpeta, "05_kardex.png"));

        // 8. Anular la boleta (cliente devolvió todo)
        await vm.IrAAsync(typeof(ComprobantesViewModel));
        var comp = (ComprobantesViewModel)vm.VistaActual!;
        comp.Seleccionada = comp.Ventas.First(v => v.NumeroCompleto == "B001-00000001");
        guion.TextoSiguiente = "Cliente devolvió la mercadería";
        await comp.AnularCommand.ExecuteAsync(null);
        prod = await sp.GetRequiredService<IProductoService>().ObtenerAsync(nuevo.Id);
        Ver(prod!.StockUnidades == 309, $"Al anular vuelve el stock (+12 → {prod.StockUnidades})");

        // 9. Cierre de caja: 50 inicial + 10 del abono (el Yape no está en el cajón)
        await vm.IrAAsync(typeof(CajaViewModel));
        Ver(caja.Resumen?.EfectivoEsperado == 60m, $"Efectivo esperado S/ 60.00 ({caja.Resumen?.EfectivoEsperado})");
        await Pausa(500);
        Capturas.GuardarVentana(main, Path.Combine(carpeta, "06_caja.png"));
        guion.MontoSiguiente = 60m;
        await caja.CerrarCommand.ExecuteAsync(null);
        Ver(guion.UltimoInfo?.Contains("cuadrada") == true, $"Cierre: \"{guion.UltimoInfo}\"");
        Ver(sesion.CajaActual is null, "La caja queda cerrada");

        // 10. Vender con caja cerrada → el sistema avisa
        await vm.IrAAsync(typeof(PuntoVentaViewModel));
        pos.AgregarProductoCommand.Execute(pos.Productos.First());
        guion.RespuestaConfirmar = false;
        await pos.CobrarCommand.ExecuteAsync(null);
        Ver(guion.UltimaPregunta?.Contains("abrir la caja") == true, "Con caja cerrada pide abrirla antes de cobrar");
        guion.RespuestaConfirmar = true;
        pos.Carrito.Clear();

        // 11. Reportes y archivos
        await vm.IrAAsync(typeof(ReportesViewModel));
        var rep = (ReportesViewModel)vm.VistaActual!;
        Ver(rep.Reporte?.CantidadVentas == 1, $"Reporte: 1 venta válida (la anulada no cuenta) → {rep.Reporte?.CantidadVentas}");
        await sp.GetRequiredService<IReporteService>().ExportarExcelAsync(DateTime.Today, DateTime.Today, Path.Combine(carpeta, "reporte.xlsx"));
        await sp.GetRequiredService<ICatalogoPdfService>().GenerarAsync(Path.Combine(carpeta, "catalogo.pdf"));
        Ver(File.Exists(Path.Combine(carpeta, "reporte.xlsx")) && File.Exists(Path.Combine(carpeta, "catalogo.pdf")), "Excel y catálogo PDF generados");

        // 12. Un vendedor no ve lo del administrador
        var vendedor = usuarios.First(u => u.Login == "vendedor");
        sesion.Iniciar(vendedor);
        var vmVend = sp.GetRequiredService<MainViewModel>();
        Ver(vmVend.Menu.All(m => !m.SoloAdmin), $"Vendedor ve {vmVend.Menu.Count} opciones (sin compras, reportes, usuarios ni configuración)");
    }

    private static async Task Pausa(int ms = 400)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }
}

/// <summary>Responde las ventanas emergentes como lo haría la persona.</summary>
public class DialogosGuion(IServiceProvider sp) : IDialogos
{
    public string Carpeta { get; set; } = "";
    public List<string> Errores { get; } = [];
    public bool RespuestaConfirmar { get; set; } = true;
    public string? UltimaPregunta { get; private set; }
    public string? UltimoInfo { get; private set; }
    public int TicketsMostrados { get; private set; }
    public Func<ProductoEditorViewModel, Task<bool>>? AlEditarProducto { get; set; }
    public Func<Cliente, Cliente>? AlEditarCliente { get; set; }
    public Func<decimal, List<PagoRequest>>? PagoSiguiente { get; set; }
    public (decimal, MedioPago, string?)? AbonoSiguiente { get; set; }
    public (TipoMovimientoStock Tipo, int Cantidad, string Motivo)? AjusteSiguiente { get; set; }
    public string? TextoSiguiente { get; set; }
    public decimal? MontoSiguiente { get; set; }

    public void Info(string titulo, string mensaje) => UltimoInfo = mensaje;
    public void Error(string mensaje) => Errores.Add(mensaje);
    public bool Confirmar(string titulo, string mensaje, string si = "", string no = "") { UltimaPregunta = mensaje; return RespuestaConfirmar; }
    public decimal? PedirMonto(string titulo, string etiqueta, decimal inicial = 0) => MontoSiguiente ?? inicial;
    public string? PedirTexto(string titulo, string etiqueta, string inicial = "") => TextoSiguiente;
    public string? GuardarArchivo(string filtro, string nombre) => Path.Combine(Carpeta, nombre);
    public string? AbrirImagen() => null;
    public string? ElegirCarpeta() => null;
    public Task<Cliente?> SeleccionarClienteAsync() => Task.FromResult<Cliente?>(null);
    public async Task<Cliente?> EditarClienteAsync(Cliente c)
    {
        var datos = AlEditarCliente?.Invoke(c) ?? c;
        var r = await sp.GetRequiredService<IClienteService>().GuardarAsync(datos);
        if (!r.Exito) Errores.Add(r.Mensaje);
        return r.Valor;
    }
    public async Task<bool> EditarProductoAsync(int? id)
    {
        var editor = sp.GetRequiredService<ProductoEditorViewModel>();
        await editor.CargarAsync(id);
        return AlEditarProducto is not null && await AlEditarProducto(editor);
    }
    public Task GestionarCategoriasAsync() => Task.CompletedTask;
    public async Task<bool> AjustarStockAsync(Producto p)
    {
        if (AjusteSiguiente is not { } a) return false;
        var r = await sp.GetRequiredService<IInventarioService>().AjustarAsync(p.Id, a.Tipo, a.Cantidad, a.Motivo);
        if (!r.Exito) Errores.Add(r.Mensaje);
        return r.Exito;
    }
    public Task<bool> EditarProveedorAsync(Proveedor p) => Task.FromResult(false);
    public Task<bool> EditarUsuarioAsync(Usuario u) => Task.FromResult(false);
    public List<PagoRequest>? Cobrar(decimal total, Cliente cliente)
    {
        var w = new CobroWindow(new CobroViewModel(total, cliente));
        w.Show();
        Capturas.GuardarVentana(w, Path.Combine(Carpeta, $"cobro_{total:0.00}.png"));
        w.Close();
        return PagoSiguiente?.Invoke(total);
    }
    public async Task MostrarTicketAsync(Venta venta)
    {
        TicketsMostrados++;
        var tickets = sp.GetRequiredService<TicketService>();
        var w = new TicketWindow(tickets, await tickets.ConstruirAsync(venta), () => tickets.ConstruirAsync(venta));
        w.Show();
        await Task.Delay(500);
        Capturas.GuardarVentana(w, Path.Combine(Carpeta, $"ticket_{venta.NumeroCompleto}.png"));
        w.Close();
    }
    public (decimal Monto, MedioPago Medio, string? Nota)? PedirAbono(Cliente cliente) => AbonoSiguiente;
    public (decimal Monto, string Concepto)? PedirMovimientoCaja(bool ingreso) => null;
    public (string Actual, string Nueva)? PedirCambioPassword() => null;
    public string? PedirNuevaPassword(string motivo) => null;
}
#endif
