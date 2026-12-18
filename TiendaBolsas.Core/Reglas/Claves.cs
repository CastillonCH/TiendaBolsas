using System.Security.Cryptography;
using System.Text;

namespace TiendaBolsas.Core.Reglas;

/// <summary>Claves de recuperación y contraseñas temporales (sin caracteres que se confunden: 0/O, 1/I/L).</summary>
public static class Claves
{
    private const string Alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
    private const string Letras = "abcdefghjkmnpqrstuvwxyz";

    /// <summary>Formato XXXX-XXXX-XXXX-XXXX (unos 79 bits de azar).</summary>
    public static string GenerarClaveRecuperacion()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 16; i++)
        {
            if (i > 0 && i % 4 == 0) sb.Append('-');
            sb.Append(Alfabeto[RandomNumberGenerator.GetInt32(Alfabeto.Length)]);
        }
        return sb.ToString();
    }

    /// <summary>Acepta la clave con o sin guiones, espacios o minúsculas.</summary>
    public static string Normalizar(string? clave) =>
        new((clave ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    /// <summary>Contraseña temporal que cumple la política: 4 letras y 4 números.</summary>
    public static string GenerarPasswordTemporal()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < 4; i++) sb.Append(Letras[RandomNumberGenerator.GetInt32(Letras.Length)]);
        for (var i = 0; i < 4; i++) sb.Append(RandomNumberGenerator.GetInt32(10));
        return sb.ToString();
    }
}
