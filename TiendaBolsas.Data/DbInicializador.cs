using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data;

public static class DbInicializador
{
    /// <summary>
    /// Bases creadas por versiones de prueba sin migraciones: se renombran (no se borran) para crear una nueva.
    /// </summary>
    public static void ApartarBaseSinMigraciones(string rutaBaseDatos)
    {
        if (!File.Exists(rutaBaseDatos)) return;
        bool tieneHistorial;
        using (var cn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={rutaBaseDatos};Pooling=False"))
        {
            cn.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name='__EFMigrationsHistory'";
            tieneHistorial = Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }
        if (tieneHistorial) return;
        var destino = Path.ChangeExtension(rutaBaseDatos, $".anterior_{DateTime.Now:yyyyMMddHHmmss}.db");
        File.Move(rutaBaseDatos, destino);
        foreach (var extra in new[] { "-wal", "-shm" })
            if (File.Exists(rutaBaseDatos + extra)) File.Delete(rutaBaseDatos + extra);
    }

    /// <param name="usuariosDemo">Crea admin/admin123 y vendedor/venta123. Solo para demostración y pruebas:
    /// en uso real la primera vez se pide crear la cuenta del administrador.</param>
    public static async Task InicializarAsync(IDbContextFactory<AppDbContext> factory, bool datosDemo = true, bool usuariosDemo = true)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        // Comprobantes simulados de versiones anteriores: se marcan como de prueba.
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE Comprobantes SET EsPrueba = 1 WHERE EsPrueba = 0 AND Mensaje LIKE '[SIMULADO]%'");

        if (await db.Configuraciones.AnyAsync()) return;

        if (usuariosDemo)
            db.Usuarios.AddRange(
                new Usuario { Nombre = "Administrador", Login = "admin", PasswordHash = PasswordHasher.Hash("admin123"), Rol = RolUsuario.Administrador },
                new Usuario { Nombre = "Vendedor", Login = "vendedor", PasswordHash = PasswordHasher.Hash("venta123"), Rol = RolUsuario.Vendedor });

        db.Clientes.Add(new Cliente { Id = Cliente.ClienteVariosId, Nombre = "CLIENTES VARIOS", TipoDocumento = TipoDocumentoIdentidad.SinDocumento });

        db.Configuraciones.Add(new Configuracion
        {
            Id = 1,
            Ruc = ValidadorDocumento.RucPendiente,
            RazonSocial = "MI TIENDA DE BOLSAS",
            NombreComercial = "Bolsas & Empaques",
            Direccion = "Mercado Central, Puesto 000 - Lima",
            Telefono = "999 999 999",
            Regimen = RegimenTributario.Mype,
            // Instalación real: solo notas de venta hasta configurar el proveedor. La demo usa el modo de prueba.
            ModoFacturacion = datosDemo ? ModoFacturacion.Simulado : ModoFacturacion.Desactivada
        });

        db.Series.AddRange(
            new Serie { TipoComprobante = TipoComprobante.NotaVenta, Codigo = "NV01" },
            new Serie { TipoComprobante = TipoComprobante.Boleta, Codigo = "B001" },
            new Serie { TipoComprobante = TipoComprobante.Factura, Codigo = "F001" });

        var categorias = new[]
        {
            new Categoria { Nombre = "Bolsas camiseta", Color = "#14B8A6" },
            new Categoria { Nombre = "Bolsas de basura", Color = "#334155" },
            new Categoria { Nombre = "Bolsas de papel / kraft", Color = "#B45309" },
            new Categoria { Nombre = "Bolsas herméticas", Color = "#2563EB" },
            new Categoria { Nombre = "Bolsas para alimentos", Color = "#16A34A" },
            new Categoria { Nombre = "Descartables", Color = "#DB2777" }
        };
        db.Categorias.AddRange(categorias);
        db.Proveedores.Add(new Proveedor { RazonSocial = "PROVEEDOR GENERAL", Telefono = "-" });
        await db.SaveChangesAsync();

        if (!datosDemo) return;

        var n = 1;
        Producto P(Categoria c, string nombre, string medida, string color, string material, int stock, decimal costo,
            params Presentacion[] pres) => new()
        {
            Codigo = $"P{n++:0000}", Nombre = nombre, Categoria = c, Medida = medida, Color = color,
            Material = material, StockUnidades = stock, StockMinimo = 500, CostoUnitario = costo,
            Presentaciones = [.. pres]
        };
        Presentacion Pr(string nombre, int factor, decimal menor, decimal mayor = 0, int desde = 0) =>
            new() { Nombre = nombre, Factor = factor, PrecioMenor = menor, PrecioMayor = mayor, CantidadMayor = desde };

        var productos = new List<Producto>
        {
            P(categorias[0], "Bolsa camiseta 12x20", "12x20\"", "Blanco", "Polietileno", 8000, 0.025m,
                Pr("Unidad", 1, 0.05m), Pr("Ciento", 100, 3.50m, 3.00m, 5), Pr("Millar", 1000, 30m, 27m, 3)),
            P(categorias[0], "Bolsa camiseta 16x24", "16x24\"", "Blanco", "Polietileno", 6000, 0.04m,
                Pr("Unidad", 1, 0.08m), Pr("Ciento", 100, 5.50m, 5.00m, 5), Pr("Millar", 1000, 48m, 44m, 3)),
            P(categorias[0], "Bolsa camiseta 20x30 color", "20x30\"", "Colores", "Polietileno", 3000, 0.07m,
                Pr("Unidad", 1, 0.15m), Pr("Ciento", 100, 9.50m, 8.50m, 5)),
            P(categorias[1], "Bolsa de basura 140 L negra", "140 L", "Negro", "Polietileno", 2000, 0.18m,
                Pr("Unidad", 1, 0.40m), Pr("Paquete x10", 10, 3.50m, 3.00m, 10), Pr("Ciento", 100, 30m)),
            P(categorias[1], "Bolsa de basura 50 L", "50 L", "Negro", "Polietileno", 400, 0.09m,
                Pr("Unidad", 1, 0.20m), Pr("Paquete x10", 10, 1.80m, 1.50m, 10)),
            P(categorias[2], "Bolsa kraft N° 12", "N° 12", "Marrón", "Papel kraft", 1500, 0.12m,
                Pr("Unidad", 1, 0.25m), Pr("Paquete x50", 50, 10m, 9m, 5)),
            P(categorias[2], "Bolsa kraft con asa", "26x12x32", "Marrón", "Papel kraft", 600, 0.45m,
                Pr("Unidad", 1, 1.00m), Pr("Paquete x25", 25, 20m, 18m, 4)),
            P(categorias[3], "Bolsa hermética 15x20", "15x20 cm", "Transparente", "Polietileno", 2500, 0.06m,
                Pr("Unidad", 1, 0.15m), Pr("Paquete x50", 50, 5.50m, 5.00m, 6)),
            P(categorias[4], "Bolsa rollo para alimentos", "30x40 cm", "Transparente", "Polietileno", 300, 4.50m,
                Pr("Rollo", 1, 8.00m, 7.00m, 12)),
            P(categorias[4], "Bolsa para pan 8x12", "8x12\"", "Blanco", "Papel", 4000, 0.03m,
                Pr("Unidad", 1, 0.06m), Pr("Ciento", 100, 4.50m, 4.00m, 10)),
            P(categorias[5], "Táper descartable 1 L", "1 L", "Blanco", "Polipropileno", 900, 0.22m,
                Pr("Unidad", 1, 0.50m), Pr("Paquete x25", 25, 11m, 10m, 4)),
            P(categorias[5], "Vaso descartable 12 oz", "12 oz", "Transparente", "PET", 1800, 0.10m,
                Pr("Unidad", 1, 0.20m), Pr("Paquete x50", 50, 8m, 7.50m, 4))
        };
        db.Productos.AddRange(productos);
        await db.SaveChangesAsync();

        foreach (var p in productos)
            db.MovimientosStock.Add(new MovimientoStock
            {
                ProductoId = p.Id, Tipo = TipoMovimientoStock.StockInicial, Cantidad = p.StockUnidades,
                StockResultante = p.StockUnidades, Referencia = "Stock inicial"
            });

        db.Clientes.AddRange(
            new Cliente { Nombre = "Juguería Doña Rosa", TipoDocumento = TipoDocumentoIdentidad.Dni, NumeroDocumento = "45678912", Telefono = "987654321", LimiteCredito = 300 },
            new Cliente { Nombre = "Pollería El Buen Sabor", TipoDocumento = TipoDocumentoIdentidad.Ruc, NumeroDocumento = "20100070970", Direccion = "Av. Principal 123", LimiteCredito = 1000 });
        await db.SaveChangesAsync();
    }
}
