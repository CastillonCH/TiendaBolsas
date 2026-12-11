using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Interfaces;

namespace TiendaBolsas.Data.Servicios;

public class ProductoService(IDbContextFactory<AppDbContext> factory, IRutasApp rutas, Sesion sesion) : IProductoService
{
    private static readonly string[] ExtensionesValidas = [".jpg", ".jpeg", ".png", ".bmp", ".gif"];

    public async Task<List<Producto>> ListarAsync(string? filtro = null, int? categoriaId = null, bool soloActivos = true)
    {
        await using var db = await factory.CreateDbContextAsync();
        var q = db.Productos.AsNoTracking().Include(p => p.Categoria).Include(p => p.Presentaciones).AsQueryable();
        if (soloActivos) q = q.Where(p => p.Activo);
        if (categoriaId is > 0) q = q.Where(p => p.CategoriaId == categoriaId);
        if (!string.IsNullOrWhiteSpace(filtro))
        {
            var f = filtro.Trim().ToLower();
            q = q.Where(p => p.Nombre.ToLower().Contains(f) || p.Codigo.ToLower().Contains(f)
                             || (p.Medida != null && p.Medida.ToLower().Contains(f))
                             || (p.Color != null && p.Color.ToLower().Contains(f))
                             || p.Presentaciones.Any(x => x.CodigoBarras == filtro.Trim()));
        }
        var lista = await q.OrderBy(p => p.Nombre).ToListAsync();
        foreach (var p in lista) p.Presentaciones = [.. p.Presentaciones.OrderBy(x => x.Factor)];
        return lista;
    }

    public async Task<Producto?> ObtenerAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Productos.AsNoTracking().Include(x => x.Categoria).Include(x => x.Presentaciones)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p is not null) p.Presentaciones = [.. p.Presentaciones.OrderBy(x => x.Factor)];
        return p;
    }

    public async Task<Producto?> BuscarPorCodigoAsync(string codigo)
    {
        codigo = codigo.Trim();
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Productos.AsNoTracking().Include(x => x.Presentaciones).Include(x => x.Categoria)
            .FirstOrDefaultAsync(x => x.Activo && (x.Codigo == codigo || x.Presentaciones.Any(pr => pr.CodigoBarras == codigo)));
        return p;
    }

    public async Task<string> SiguienteCodigoAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var codigos = await db.Productos.Select(p => p.Codigo).ToListAsync();
        var max = codigos.Where(c => c.StartsWith('P') && int.TryParse(c[1..], out _))
            .Select(c => int.Parse(c[1..])).DefaultIfEmpty(0).Max();
        return $"P{max + 1:0000}";
    }

    public string? RutaImagen(string? nombreArchivo)
    {
        if (string.IsNullOrWhiteSpace(nombreArchivo)) return null;
        var ruta = Path.Combine(rutas.CarpetaImagenes, nombreArchivo);
        return File.Exists(ruta) ? ruta : null;
    }

    public async Task<Resultado<Producto>> GuardarAsync(Producto producto, string? rutaImagenNueva, bool quitarImagen)
    {
        var error = Validar(producto);
        if (error is not null) return Resultado<Producto>.Falla(error);

        await using var db = await factory.CreateDbContextAsync();
        producto.Codigo = producto.Codigo.Trim().ToUpper();
        if (await db.Productos.AnyAsync(p => p.Codigo == producto.Codigo && p.Id != producto.Id))
            return Resultado<Producto>.Falla("Ya existe un producto con ese código.");

        Producto entidad;
        if (producto.Id == 0)
        {
            entidad = new Producto();
            db.Productos.Add(entidad);
        }
        else
        {
            entidad = await db.Productos.Include(p => p.Presentaciones).FirstOrDefaultAsync(p => p.Id == producto.Id)
                      ?? throw new InvalidOperationException("Producto no encontrado.");
        }

        entidad.Codigo = producto.Codigo;
        entidad.Nombre = producto.Nombre.Trim();
        entidad.Descripcion = producto.Descripcion;
        entidad.CategoriaId = producto.CategoriaId;
        entidad.Medida = producto.Medida;
        entidad.Color = producto.Color;
        entidad.Material = producto.Material;
        entidad.Grosor = producto.Grosor;
        entidad.StockMinimo = producto.StockMinimo;
        entidad.CostoUnitario = producto.CostoUnitario;
        entidad.Activo = producto.Activo;

        // Presentaciones: actualizar, agregar y quitar.
        var idsEntrantes = producto.Presentaciones.Where(p => p.Id > 0).Select(p => p.Id).ToHashSet();
        foreach (var quitar in entidad.Presentaciones.Where(p => !idsEntrantes.Contains(p.Id)).ToList())
            entidad.Presentaciones.Remove(quitar);
        foreach (var pr in producto.Presentaciones)
        {
            var destino = pr.Id > 0 ? entidad.Presentaciones.FirstOrDefault(x => x.Id == pr.Id) : null;
            if (destino is null)
            {
                destino = new Presentacion();
                entidad.Presentaciones.Add(destino);
            }
            destino.Nombre = pr.Nombre.Trim();
            destino.Factor = pr.Factor;
            destino.PrecioMenor = pr.PrecioMenor;
            destino.PrecioMayor = pr.PrecioMayor;
            destino.CantidadMayor = pr.CantidadMayor;
            destino.CodigoBarras = string.IsNullOrWhiteSpace(pr.CodigoBarras) ? null : pr.CodigoBarras.Trim();
        }

        // Imagen
        if (quitarImagen && entidad.Imagen is not null)
        {
            BorrarImagen(entidad.Imagen);
            entidad.Imagen = null;
        }
        if (!string.IsNullOrWhiteSpace(rutaImagenNueva) && File.Exists(rutaImagenNueva))
        {
            var ext = Path.GetExtension(rutaImagenNueva).ToLowerInvariant();
            if (!ExtensionesValidas.Contains(ext)) return Resultado<Producto>.Falla("Formato de imagen no soportado. Usa JPG o PNG.");
            var nombre = $"{entidad.Codigo}_{DateTime.Now:yyyyMMddHHmmss}{ext}";
            File.Copy(rutaImagenNueva, Path.Combine(rutas.CarpetaImagenes, nombre), true);
            if (entidad.Imagen is not null) BorrarImagen(entidad.Imagen);
            entidad.Imagen = nombre;
        }

        var esNuevo = producto.Id == 0;
        if (esNuevo && producto.StockUnidades > 0)
        {
            entidad.StockUnidades = producto.StockUnidades;
        }
        await db.SaveChangesAsync();

        if (esNuevo && producto.StockUnidades > 0)
        {
            db.MovimientosStock.Add(new MovimientoStock
            {
                ProductoId = entidad.Id, Tipo = TipoMovimientoStock.StockInicial, Cantidad = entidad.StockUnidades,
                StockResultante = entidad.StockUnidades, Referencia = "Stock inicial", UsuarioId = sesion.UsuarioActual?.Id
            });
            await db.SaveChangesAsync();
        }
        return Resultado<Producto>.Ok(entidad, "Producto guardado.");
    }

    public async Task<Resultado> CambiarEstadoAsync(int id, bool activo)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Productos.Where(p => p.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Activo, activo));
        return Resultado.Ok(activo ? "Producto activado." : "Producto desactivado.");
    }

    private void BorrarImagen(string nombre)
    {
        try { File.Delete(Path.Combine(rutas.CarpetaImagenes, nombre)); } catch { /* la imagen puede estar en uso */ }
    }

    private static string? Validar(Producto p)
    {
        if (string.IsNullOrWhiteSpace(p.Codigo)) return "El código es obligatorio.";
        if (string.IsNullOrWhiteSpace(p.Nombre)) return "El nombre es obligatorio.";
        if (p.CategoriaId <= 0) return "Selecciona una categoría.";
        if (p.Presentaciones.Count == 0) return "Agrega al menos una presentación (por ejemplo: Unidad).";
        if (p.Presentaciones.Any(x => string.IsNullOrWhiteSpace(x.Nombre))) return "Todas las presentaciones necesitan nombre.";
        if (p.Presentaciones.Any(x => x.Factor < 1)) return "El factor de cada presentación debe ser 1 o más.";
        if (p.Presentaciones.Any(x => x.PrecioMenor <= 0)) return "Cada presentación debe tener precio por menor.";
        if (p.Presentaciones.Any(x => x.CantidadMayor > 0 && (x.PrecioMayor <= 0 || x.PrecioMayor > x.PrecioMenor)))
            return "El precio por mayor debe ser mayor a 0 y menor o igual al precio por menor.";
        if (p.Presentaciones.GroupBy(x => x.Nombre.Trim().ToLower()).Any(g => g.Count() > 1))
            return "Hay presentaciones con el mismo nombre.";
        if (p.StockMinimo < 0 || p.StockUnidades < 0) return "El stock no puede ser negativo.";
        return null;
    }
}
