using Microsoft.EntityFrameworkCore;
using TiendaBolsas.Core.Dtos;
using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Interfaces;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Data.Servicios;

public class AuthService(IDbContextFactory<AppDbContext> factory) : IAuthService
{
    public async Task<Resultado<Usuario>> IniciarSesionAsync(string login, string password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Login == login.Trim().ToLower());
        if (u is null || !PasswordHasher.Verificar(password, u.PasswordHash))
            return Resultado<Usuario>.Falla("Usuario o contraseña incorrectos.");
        if (!u.Activo) return Resultado<Usuario>.Falla("El usuario está desactivado.");
        return Resultado<Usuario>.Ok(u, $"Bienvenido, {u.Nombre}");
    }

    public async Task<Resultado> CambiarPasswordAsync(int usuarioId, string actual, string nueva)
    {
        if (PasswordHasher.ValidarPolitica(nueva) is { } errorPolitica) return Resultado.Falla(errorPolitica);
        await using var db = await factory.CreateDbContextAsync();
        var u = await db.Usuarios.FindAsync(usuarioId);
        if (u is null || !PasswordHasher.Verificar(actual, u.PasswordHash))
            return Resultado.Falla("La contraseña actual no es correcta.");
        u.PasswordHash = PasswordHasher.Hash(nueva);
        await db.SaveChangesAsync();
        return Resultado.Ok("Contraseña actualizada.");
    }
}

public class UsuarioService(IDbContextFactory<AppDbContext> factory) : IUsuarioService
{
    public async Task<List<Usuario>> ListarAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Usuarios.AsNoTracking().OrderBy(u => u.Nombre).ToListAsync();
    }

    public async Task<bool> HayUsuariosAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Usuarios.AnyAsync();
    }

    public async Task<Resultado> GuardarAsync(Usuario usuario, string? nuevaPassword)
    {
        if (string.IsNullOrWhiteSpace(usuario.Nombre) || string.IsNullOrWhiteSpace(usuario.Login))
            return Resultado.Falla("Nombre y usuario son obligatorios.");
        usuario.Login = usuario.Login.Trim().ToLower();
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Usuarios.AnyAsync(u => u.Login == usuario.Login && u.Id != usuario.Id))
            return Resultado.Falla("Ya existe un usuario con ese nombre de acceso.");

        if (usuario.Id == 0)
        {
            if (PasswordHasher.ValidarPolitica(nuevaPassword) is { } errorPolitica) return Resultado.Falla(errorPolitica);
            usuario.PasswordHash = PasswordHasher.Hash(nuevaPassword!);
            db.Usuarios.Add(usuario);
        }
        else
        {
            var actual = await db.Usuarios.FindAsync(usuario.Id);
            if (actual is null) return Resultado.Falla("Usuario no encontrado.");
            var dejaDeSerAdmin = actual.Rol == RolUsuario.Administrador && (usuario.Rol != RolUsuario.Administrador || !usuario.Activo);
            if (dejaDeSerAdmin && !await db.Usuarios.AnyAsync(u => u.Id != usuario.Id && u.Activo && u.Rol == RolUsuario.Administrador))
                return Resultado.Falla("Debe quedar al menos un administrador activo; si no, nadie podría entrar a Configuración.");
            actual.Nombre = usuario.Nombre;
            actual.Login = usuario.Login;
            actual.Rol = usuario.Rol;
            actual.Activo = usuario.Activo;
            if (!string.IsNullOrWhiteSpace(nuevaPassword))
            {
                if (PasswordHasher.ValidarPolitica(nuevaPassword) is { } errorPolitica) return Resultado.Falla(errorPolitica);
                actual.PasswordHash = PasswordHasher.Hash(nuevaPassword);
            }
        }
        await db.SaveChangesAsync();
        return Resultado.Ok("Usuario guardado.");
    }
}

public class CategoriaService(IDbContextFactory<AppDbContext> factory) : ICategoriaService
{
    public async Task<List<Categoria>> ListarAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Categorias.AsNoTracking().OrderBy(c => c.Nombre).ToListAsync();
    }

    public async Task<Resultado> GuardarAsync(Categoria categoria)
    {
        if (string.IsNullOrWhiteSpace(categoria.Nombre)) return Resultado.Falla("El nombre es obligatorio.");
        await using var db = await factory.CreateDbContextAsync();
        if (categoria.Id == 0) db.Categorias.Add(new Categoria { Nombre = categoria.Nombre.Trim(), Color = categoria.Color });
        else
        {
            var c = await db.Categorias.FindAsync(categoria.Id);
            if (c is null) return Resultado.Falla("Categoría no encontrada.");
            c.Nombre = categoria.Nombre.Trim();
            c.Color = categoria.Color;
        }
        await db.SaveChangesAsync();
        return Resultado.Ok("Categoría guardada.");
    }

    public async Task<Resultado> EliminarAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await db.Productos.AnyAsync(p => p.CategoriaId == id))
            return Resultado.Falla("No se puede eliminar: la categoría tiene productos.");
        await db.Categorias.Where(c => c.Id == id).ExecuteDeleteAsync();
        return Resultado.Ok("Categoría eliminada.");
    }
}

public class ProveedorService(IDbContextFactory<AppDbContext> factory) : IProveedorService
{
    public async Task<List<Proveedor>> ListarAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Proveedores.AsNoTracking().Where(p => p.Activo).OrderBy(p => p.RazonSocial).ToListAsync();
    }

    public async Task<Resultado> GuardarAsync(Proveedor proveedor)
    {
        if (string.IsNullOrWhiteSpace(proveedor.RazonSocial)) return Resultado.Falla("La razón social es obligatoria.");
        if (!string.IsNullOrWhiteSpace(proveedor.Ruc) && !ValidadorDocumento.EsRucValido(proveedor.Ruc))
            return Resultado.Falla("El RUC no es válido.");
        await using var db = await factory.CreateDbContextAsync();
        if (proveedor.Id == 0) db.Proveedores.Add(proveedor);
        else db.Proveedores.Update(proveedor);
        await db.SaveChangesAsync();
        return Resultado.Ok("Proveedor guardado.");
    }
}

public class ConfiguracionService(IDbContextFactory<AppDbContext> factory) : IConfiguracionService
{
    public async Task<Configuracion> ObtenerAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Configuraciones.AsNoTracking().FirstAsync();
    }

    public async Task<Resultado> GuardarAsync(Configuracion c)
    {
        if (!ValidadorDocumento.EsRucValido(c.Ruc) && c.Ruc != ValidadorDocumento.RucPendiente)
            return Resultado.Falla("El RUC de la empresa no es válido.");
        if (string.IsNullOrWhiteSpace(c.RazonSocial)) return Resultado.Falla("La razón social es obligatoria.");
        await using var db = await factory.CreateDbContextAsync();
        db.Configuraciones.Update(c);
        await db.SaveChangesAsync();
        return Resultado.Ok("Configuración guardada.");
    }

    public async Task<List<Serie>> SeriesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Series.AsNoTracking().OrderBy(s => s.TipoComprobante).ToListAsync();
    }

    public async Task<Resultado> GuardarSeriesAsync(IEnumerable<Serie> series)
    {
        await using var db = await factory.CreateDbContextAsync();
        foreach (var s in series)
        {
            var codigo = s.Codigo.Trim().ToUpper();
            if (codigo.Length != 4) return Resultado.Falla($"La serie '{codigo}' debe tener 4 caracteres.");
            if (s.TipoComprobante == Core.Enums.TipoComprobante.Boleta && !codigo.StartsWith('B'))
                return Resultado.Falla("La serie de boleta debe empezar con B.");
            if (s.TipoComprobante == Core.Enums.TipoComprobante.Factura && !codigo.StartsWith('F'))
                return Resultado.Falla("La serie de factura debe empezar con F.");
            var actual = await db.Series.FindAsync(s.Id);
            if (actual is null) continue;
            if (actual.Codigo != codigo)
            {
                actual.Codigo = codigo;
                actual.UltimoNumero = 0;
            }
        }
        await db.SaveChangesAsync();
        return Resultado.Ok("Series guardadas.");
    }
}
