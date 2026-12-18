using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using TiendaBolsas.App.Dialogos;
using TiendaBolsas.App.VistasModelo;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.App.Servicios;

/// <summary>Todo lo que abre ventanas modales pasa por aquí: los ViewModels no conocen las vistas.</summary>
public interface IDialogos
{
    void Info(string titulo, string mensaje);
    void Error(string mensaje);
    bool Confirmar(string titulo, string mensaje, string si = "Sí, continuar", string no = "Cancelar");
    decimal? PedirMonto(string titulo, string etiqueta, decimal inicial = 0);
    string? PedirTexto(string titulo, string etiqueta, string inicial = "");
    string? GuardarArchivo(string filtro, string nombre);
    string? AbrirImagen();
    string? AbrirArchivo(string filtro, string carpetaInicial);
    string? ElegirCarpeta();
    Task<Cliente?> SeleccionarClienteAsync();
    Task<Cliente?> EditarClienteAsync(Cliente cliente);
    Task<bool> EditarProductoAsync(int? productoId);
    Task GestionarCategoriasAsync();
    Task<bool> AjustarStockAsync(Producto producto);
    Task<bool> EditarProveedorAsync(Proveedor proveedor);
    Task<bool> EditarUsuarioAsync(Usuario usuario);
    List<PagoRequest>? Cobrar(decimal total, Cliente cliente);
    Task MostrarTicketAsync(Venta venta);
    (decimal Monto, MedioPago Medio, string? Nota)? PedirAbono(Cliente cliente);
    (decimal Monto, string Concepto)? PedirMovimientoCaja(bool ingreso);
    (string Actual, string Nueva)? PedirCambioPassword();
    string? PedirNuevaPassword(string motivo);
    string? PedirPasswordActual(string motivo);
    void MostrarClaveRecuperacion(string clave, string login);
    void MostrarPasswordTemporal(string nombre, string login, string temporal);
    /// <summary>"¿Olvidaste tu contraseña?": pide la clave de recuperación y la nueva contraseña.</summary>
    Task<bool> RecuperarPasswordAsync(string loginInicial);
}

public class ServicioDialogos(IServiceProvider sp) : IDialogos
{
    public void Info(string titulo, string mensaje) => new MensajeWindow(titulo, mensaje, TipoMensaje.Info).ShowDialog();

    public void Error(string mensaje) => new MensajeWindow("Atención", mensaje, TipoMensaje.Error, "Entendido").ShowDialog();

    public bool Confirmar(string titulo, string mensaje, string si = "Sí, continuar", string no = "Cancelar") =>
        new MensajeWindow(titulo, mensaje, TipoMensaje.Pregunta, si, no).ShowDialog() == true;

    public decimal? PedirMonto(string titulo, string etiqueta, decimal inicial = 0)
    {
        var f = new FormularioWindow(titulo, etiqueta, [new Campo("monto", "Monto (S/)", TipoCampo.Monto) { Valor = inicial, Obligatorio = true }],
            v => Task.FromResult((decimal?)v["monto"] < 0 ? "El monto no puede ser negativo." : null), "Aceptar", 360);
        return f.ShowDialog() == true ? (decimal?)f.Valores["monto"] : null;
    }

    public string? PedirTexto(string titulo, string etiqueta, string inicial = "")
    {
        var f = new FormularioWindow(titulo, etiqueta, [new Campo("texto", "Detalle", TipoCampo.TextoLargo) { Valor = inicial, Obligatorio = true }],
            null, "Aceptar", 400);
        return f.ShowDialog() == true ? f.Valores["texto"] as string : null;
    }

    public string? GuardarArchivo(string filtro, string nombre)
    {
        var d = new SaveFileDialog { Filter = filtro, FileName = nombre, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public string? AbrirImagen()
    {
        var d = new OpenFileDialog
        {
            Title = "Elegir foto del producto",
            Filter = "Imágenes (JPG, PNG)|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
        };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public string? AbrirArchivo(string filtro, string carpetaInicial)
    {
        var d = new OpenFileDialog { Filter = filtro, InitialDirectory = carpetaInicial };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public string? ElegirCarpeta()
    {
        var d = new OpenFolderDialog { Title = "Carpeta para los respaldos (ej. una USB o Google Drive)" };
        return d.ShowDialog() == true ? d.FolderName : null;
    }

    public async Task<Cliente?> SeleccionarClienteAsync()
    {
        var vm = sp.GetRequiredService<SeleccionarClienteViewModel>();
        var w = new SeleccionarClienteWindow(vm);
        await Task.Yield();
        return w.ShowDialog() == true ? vm.Seleccionado : null;
    }

    public async Task<Cliente?> EditarClienteAsync(Cliente c)
    {
        await Task.Yield();
        var servicio = sp.GetRequiredService<IClienteService>();
        Cliente? guardado = null;
        var tipos = new[] { TipoDocumentoIdentidad.Dni, TipoDocumentoIdentidad.Ruc, TipoDocumentoIdentidad.CarnetExtranjeria, TipoDocumentoIdentidad.SinDocumento };
        var conv = new Convertidores.EnumTextoConverter();
        var campos = new[]
        {
            new Campo("tipo", "Tipo de documento", TipoCampo.Opciones) { Opciones = tipos, Valor = c.TipoDocumento, Medio = true,
                TextoOpcion = o => (string)conv.Convert(o, typeof(string), null, System.Globalization.CultureInfo.CurrentCulture) },
            new Campo("doc", "N° de documento") { Valor = c.NumeroDocumento, Medio = true, Placeholder = "DNI 8 / RUC 11 dígitos" },
            new Campo("nombre", "Nombre o razón social") { Valor = c.Nombre, Obligatorio = true },
            new Campo("direccion", "Dirección") { Valor = c.Direccion, Ayuda = "Obligatoria para facturas." },
            new Campo("telefono", "Teléfono / WhatsApp") { Valor = c.Telefono, Medio = true },
            new Campo("limite", "Límite de crédito (S/)", TipoCampo.Monto) { Valor = c.LimiteCredito, Medio = true, Ayuda = "0 = sin límite" }
        };
        var f = new FormularioWindow(c.Id == 0 ? "Nuevo cliente" : "Editar cliente", "Los clientes registrados pueden comprar al crédito y recibir factura.",
            campos, async v =>
            {
                var r = await servicio.GuardarAsync(new Cliente
                {
                    Id = c.Id, TipoDocumento = (TipoDocumentoIdentidad)v["tipo"]!, NumeroDocumento = v["doc"] as string,
                    Nombre = ((string)v["nombre"]!).ToUpper(), Direccion = v["direccion"] as string, Telefono = v["telefono"] as string,
                    LimiteCredito = v["limite"] as decimal? ?? 0, SaldoDeuda = c.SaldoDeuda, Activo = true
                });
                guardado = r.Valor;
                return r.Exito ? null : r.Mensaje;
            });
        return f.ShowDialog() == true ? guardado : null;
    }

    public async Task<bool> EditarProductoAsync(int? productoId)
    {
        var vm = sp.GetRequiredService<ProductoEditorViewModel>();
        await vm.CargarAsync(productoId);
        return new ProductoEditorWindow(vm).ShowDialog() == true;
    }

    public async Task GestionarCategoriasAsync()
    {
        await Task.Yield();
        new CategoriasWindow(sp.GetRequiredService<ICategoriaService>()).ShowDialog();
    }

    public async Task<bool> AjustarStockAsync(Producto p)
    {
        await Task.Yield();
        var inventario = sp.GetRequiredService<IInventarioService>();
        var tipos = new[] { TipoMovimientoStock.AjustePositivo, TipoMovimientoStock.AjusteNegativo, TipoMovimientoStock.Merma };
        var conv = new Convertidores.EnumTextoConverter();
        var presentaciones = p.Presentaciones.OrderBy(x => x.Factor).ToList();
        var campos = new[]
        {
            new Campo("tipo", "Tipo de ajuste", TipoCampo.Opciones) { Opciones = tipos, Valor = TipoMovimientoStock.AjustePositivo, Medio = true,
                TextoOpcion = o => (string)conv.Convert(o, typeof(string), null, System.Globalization.CultureInfo.CurrentCulture) },
            new Campo("pres", "Presentación", TipoCampo.Opciones) { Opciones = presentaciones, Valor = presentaciones.FirstOrDefault(), Medio = true },
            new Campo("cantidad", "Cantidad", TipoCampo.Entero) { Obligatorio = true, Ayuda = $"Stock actual: {p.StockUnidades:N0} unidades" },
            new Campo("motivo", "Motivo", TipoCampo.TextoLargo) { Obligatorio = true, Placeholder = "Ej. Conteo físico, bolsas rotas..." }
        };
        var f = new FormularioWindow("Ajustar inventario", p.Nombre, campos, async v =>
        {
            var factor = (v["pres"] as Presentacion)?.Factor ?? 1;
            var r = await inventario.AjustarAsync(p.Id, (TipoMovimientoStock)v["tipo"]!, ((int?)v["cantidad"] ?? 0) * factor, (string)v["motivo"]!);
            if (r.Exito) App.Notificador.Exito(r.Mensaje);
            return r.Exito ? null : r.Mensaje;
        });
        return f.ShowDialog() == true;
    }

    public async Task<bool> EditarProveedorAsync(Proveedor p)
    {
        await Task.Yield();
        var servicio = sp.GetRequiredService<IProveedorService>();
        var campos = new[]
        {
            new Campo("razon", "Razón social / nombre") { Valor = p.RazonSocial, Obligatorio = true },
            new Campo("ruc", "RUC") { Valor = p.Ruc, Medio = true },
            new Campo("telefono", "Teléfono") { Valor = p.Telefono, Medio = true },
            new Campo("direccion", "Dirección") { Valor = p.Direccion }
        };
        var f = new FormularioWindow(p.Id == 0 ? "Nuevo proveedor" : "Editar proveedor", null, campos, async v =>
        {
            var r = await servicio.GuardarAsync(new Proveedor
            {
                Id = p.Id, RazonSocial = ((string)v["razon"]!).ToUpper(), Ruc = NullSiVacio(v["ruc"]),
                Telefono = NullSiVacio(v["telefono"]), Direccion = NullSiVacio(v["direccion"])
            });
            return r.Exito ? null : r.Mensaje;
        });
        return f.ShowDialog() == true;
    }

    public async Task<bool> EditarUsuarioAsync(Usuario u)
    {
        await Task.Yield();
        var servicio = sp.GetRequiredService<IUsuarioService>();
        var conv = new Convertidores.EnumTextoConverter();
        var campos = new[]
        {
            new Campo("nombre", "Nombre completo") { Valor = u.Nombre, Obligatorio = true },
            new Campo("login", "Usuario (para ingresar)") { Valor = u.Login, Obligatorio = true, Medio = true },
            new Campo("rol", "Rol", TipoCampo.Opciones) { Opciones = Enum.GetValues<RolUsuario>(), Valor = u.Id == 0 ? RolUsuario.Vendedor : u.Rol, Medio = true,
                TextoOpcion = o => (string)conv.Convert(o, typeof(string), null, System.Globalization.CultureInfo.CurrentCulture) },
            new Campo("pass", u.Id == 0 ? "Contraseña" : "Nueva contraseña (opcional)", TipoCampo.Password) { Obligatorio = u.Id == 0, Ayuda = "Mínimo 8 caracteres, con letras y números." },
            new Campo("activo", "Usuario activo", TipoCampo.Check) { Valor = u.Id == 0 || u.Activo }
        };
        var f = new FormularioWindow(u.Id == 0 ? "Nuevo usuario" : "Editar usuario", "El vendedor no ve utilidades, compras, reportes ni configuración.", campos, async v =>
        {
            var r = await servicio.GuardarAsync(new Usuario
            {
                Id = u.Id, Nombre = (string)v["nombre"]!, Login = (string)v["login"]!, Rol = (RolUsuario)v["rol"]!, Activo = v["activo"] is true
            }, NullSiVacio(v["pass"]));
            return r.Exito ? null : r.Mensaje;
        });
        return f.ShowDialog() == true;
    }

    public List<PagoRequest>? Cobrar(decimal total, Cliente cliente)
    {
        var vm = new CobroViewModel(total, cliente);
        return new CobroWindow(vm).ShowDialog() == true ? vm.Pagos() : null;
    }

    public async Task MostrarTicketAsync(Venta venta)
    {
        var tickets = sp.GetRequiredService<TicketService>();
        var doc = await tickets.ConstruirAsync(venta);
        new TicketWindow(tickets, doc, () => tickets.ConstruirAsync(venta)).ShowDialog();
    }

    public (decimal Monto, MedioPago Medio, string? Nota)? PedirAbono(Cliente c)
    {
        var medios = new[] { MedioPago.Efectivo, MedioPago.Yape, MedioPago.Plin, MedioPago.Transferencia, MedioPago.Tarjeta };
        var campos = new[]
        {
            new Campo("monto", "Monto del abono (S/)", TipoCampo.Monto) { Valor = c.SaldoDeuda, Obligatorio = true, Medio = true },
            new Campo("medio", "Medio de pago", TipoCampo.Opciones) { Opciones = medios, Valor = MedioPago.Efectivo, Medio = true },
            new Campo("nota", "Nota (opcional)") { Placeholder = "Ej. Pago parcial" }
        };
        var f = new FormularioWindow("Registrar abono", $"{c.Nombre} · Deuda actual: S/ {c.SaldoDeuda:N2}", campos,
            v => Task.FromResult((decimal?)v["monto"] is null or <= 0 ? "Ingresa un monto válido." : null), "Registrar abono");
        if (f.ShowDialog() != true) return null;
        return ((decimal)f.Valores["monto"]!, (MedioPago)f.Valores["medio"]!, NullSiVacio(f.Valores["nota"]));
    }

    public (decimal Monto, string Concepto)? PedirMovimientoCaja(bool ingreso)
    {
        var campos = new[]
        {
            new Campo("monto", "Monto (S/)", TipoCampo.Monto) { Obligatorio = true },
            new Campo("concepto", "Concepto") { Obligatorio = true, Placeholder = ingreso ? "Ej. Sencillo adicional" : "Ej. Pago de estiba, almuerzo, taxi" }
        };
        var f = new FormularioWindow(ingreso ? "Ingreso de efectivo" : "Salida de efectivo (gasto)", null, campos,
            v => Task.FromResult((decimal?)v["monto"] is null or <= 0 ? "Ingresa un monto válido." : null), "Registrar", 380);
        if (f.ShowDialog() != true) return null;
        return ((decimal)f.Valores["monto"]!, (string)f.Valores["concepto"]!);
    }

    public (string Actual, string Nueva)? PedirCambioPassword()
    {
        var campos = new[]
        {
            new Campo("actual", "Contraseña actual", TipoCampo.Password) { Obligatorio = true },
            new Campo("nueva", "Nueva contraseña", TipoCampo.Password) { Obligatorio = true, Ayuda = "Mínimo 8 caracteres, con letras y números." },
            new Campo("repetir", "Repite la nueva contraseña", TipoCampo.Password) { Obligatorio = true }
        };
        var f = new FormularioWindow("Cambiar contraseña", null, campos,
            v => Task.FromResult((string?)v["nueva"] != (string?)v["repetir"] ? "Las contraseñas no coinciden." : null), "Cambiar", 360);
        if (f.ShowDialog() != true) return null;
        return ((string)f.Valores["actual"]!, (string)f.Valores["nueva"]!);
    }

    public string? PedirNuevaPassword(string motivo)
    {
        var campos = new[]
        {
            new Campo("nueva", "Nueva contraseña", TipoCampo.Password) { Obligatorio = true, Ayuda = "Mínimo 8 caracteres, con letras y números." },
            new Campo("repetir", "Repite la nueva contraseña", TipoCampo.Password) { Obligatorio = true }
        };
        var f = new FormularioWindow("Cambiar contraseña", motivo, campos,
            v => Task.FromResult(VistasModelo.LoginViewModel.ValidarPassword((string)v["nueva"]!, (string)v["repetir"]!)), "Guardar y entrar", 380);
        return f.ShowDialog() == true ? (string)f.Valores["nueva"]! : null;
    }

    public string? PedirPasswordActual(string motivo)
    {
        var f = new FormularioWindow("Confirma tu identidad", motivo,
            [new Campo("actual", "Contraseña actual", TipoCampo.Password) { Obligatorio = true }], null, "Continuar", 380);
        return f.ShowDialog() == true ? (string)f.Valores["actual"]! : null;
    }

    public void MostrarClaveRecuperacion(string clave, string login) =>
        new SecretoWindow("Tu clave de recuperación",
            "Si olvidas tu contraseña, esta clave te permite crear una nueva desde \"¿Olvidaste tu contraseña?\". " +
            "Guárdala fuera de la computadora (papel o celular). Sin ella y sin otro administrador no se puede recuperar la cuenta.",
            clave, $"Usuario: {login}", exigirConfirmacion: true).ShowDialog();

    public void MostrarPasswordTemporal(string nombre, string login, string temporal) =>
        new SecretoWindow("Contraseña temporal",
            $"Entrégale esta contraseña a {nombre}. Al ingresar con el usuario \"{login}\" el sistema le pedirá cambiarla por una propia.",
            temporal, $"Usuario: {login}", exigirConfirmacion: false).ShowDialog();

    public async Task<bool> RecuperarPasswordAsync(string loginInicial)
    {
        var auth = sp.GetRequiredService<IAuthService>();
        string? nuevaClave = null;
        string login = "";
        var campos = new[]
        {
            new Campo("login", "Usuario administrador") { Valor = loginInicial, Obligatorio = true },
            new Campo("clave", "Clave de recuperación") { Obligatorio = true, Placeholder = "XXXX-XXXX-XXXX-XXXX" },
            new Campo("nueva", "Nueva contraseña", TipoCampo.Password) { Obligatorio = true, Medio = true, Ayuda = "Mínimo 8 caracteres, con letras y números." },
            new Campo("repetir", "Repite la contraseña", TipoCampo.Password) { Obligatorio = true, Medio = true }
        };
        var f = new FormularioWindow("Recuperar contraseña",
            "Usa la clave de recuperación que guardaste al crear tu cuenta. Si eres vendedor, pide al administrador una contraseña temporal.",
            campos, async v =>
            {
                if ((string?)v["nueva"] != (string?)v["repetir"]) return "Las contraseñas no coinciden.";
                login = ((string)v["login"]!).Trim();
                var r = await auth.RecuperarConClaveAsync(login, (string)v["clave"]!, (string)v["nueva"]!);
                if (!r.Exito) return r.Mensaje;
                nuevaClave = r.Valor;
                return null;
            }, "Cambiar contraseña", 440);
        if (f.ShowDialog() != true || nuevaClave is null) return false;
        Info("Contraseña cambiada", "Listo. Ahora ingresa con tu nueva contraseña.\n\nTu clave de recuperación anterior ya no sirve: a continuación verás la nueva.");
        MostrarClaveRecuperacion(nuevaClave, login);
        return true;
    }

    private static string? NullSiVacio(object? v) => v is string s && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;
}
