using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Entidades;

namespace TiendaBolsas.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Presentacion> Presentaciones => Set<Presentacion>();
    public DbSet<MovimientoStock> MovimientosStock => Set<MovimientoStock>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<DetalleCompra> DetallesCompra => Set<DetalleCompra>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<MovimientoCredito> MovimientosCredito => Set<MovimientoCredito>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<DetalleVenta> DetallesVenta => Set<DetalleVenta>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<ComprobanteElectronico> Comprobantes => Set<ComprobanteElectronico>();
    public DbSet<Caja> Cajas => Set<Caja>();
    public DbSet<MovimientoCaja> MovimientosCaja => Set<MovimientoCaja>();
    public DbSet<Serie> Series => Set<Serie>();
    public DbSet<Configuracion> Configuraciones => Set<Configuracion>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite no suma ni compara decimal; se guarda como REAL y se redondea en la lógica.
        builder.Properties<decimal>().HaveConversion<double>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Usuario>().HasIndex(u => u.Login).IsUnique();
        b.Entity<Producto>().HasIndex(p => p.Codigo).IsUnique();
        b.Entity<Producto>().HasOne(p => p.Categoria).WithMany(c => c.Productos)
            .HasForeignKey(p => p.CategoriaId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Producto>().Ignore(p => p.StockBajo);
        b.Entity<Presentacion>().HasOne(p => p.Producto).WithMany(p => p.Presentaciones)
            .HasForeignKey(p => p.ProductoId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Presentacion>().HasIndex(p => p.CodigoBarras);
        b.Entity<Cliente>().HasIndex(c => c.NumeroDocumento);
        b.Entity<Cliente>().Ignore(c => c.EsVarios);
        b.Entity<Venta>().HasIndex(v => new { v.Serie, v.Numero }).IsUnique();
        b.Entity<Venta>().HasIndex(v => v.Fecha);
        b.Entity<Venta>().Ignore(v => v.NumeroCompleto);
        b.Entity<Venta>().HasMany(v => v.Detalles).WithOne().HasForeignKey(d => d.VentaId);
        b.Entity<Venta>().HasMany(v => v.Pagos).WithOne().HasForeignKey(p => p.VentaId);
        b.Entity<Venta>().HasOne(v => v.Comprobante).WithOne(c => c.Venta)
            .HasForeignKey<ComprobanteElectronico>(c => c.VentaId);
        b.Entity<Compra>().HasMany(c => c.Detalles).WithOne().HasForeignKey(d => d.CompraId);
        b.Entity<Caja>().HasMany(c => c.Movimientos).WithOne().HasForeignKey(m => m.CajaId);
        b.Entity<Serie>().HasIndex(s => s.Codigo).IsUnique();
        b.Entity<Configuracion>().Ignore(c => c.AfectoIgv).Ignore(c => c.PuedeEmitirFactura).Ignore(c => c.EmiteElectronicos);
        b.Entity<MovimientoStock>().HasIndex(m => new { m.ProductoId, m.Fecha });
    }
}
