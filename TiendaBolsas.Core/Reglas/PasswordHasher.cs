using System.Security.Cryptography;

namespace TiendaBolsas.Core.Reglas;

/// <summary>Hash PBKDF2-SHA256 con sal aleatoria. Formato: iteraciones.sal.hash</summary>
public static class PasswordHasher
{
    private const int Iteraciones = 100_000;

    public static string Hash(string password)
    {
        var sal = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, sal, Iteraciones, HashAlgorithmName.SHA256, 32);
        return $"{Iteraciones}.{Convert.ToBase64String(sal)}.{Convert.ToBase64String(hash)}";
    }

    /// <summary>Política mínima: 8 caracteres con letras y números. Devuelve el error o null.</summary>
    public static string? ValidarPolitica(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8) return "La contraseña debe tener al menos 8 caracteres.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit)) return "La contraseña debe combinar letras y números.";
        return null;
    }

    public static bool Verificar(string password, string almacenado)
    {
        var partes = almacenado.Split('.');
        if (partes.Length != 3 || !int.TryParse(partes[0], out var iter)) return false;
        var sal = Convert.FromBase64String(partes[1]);
        var esperado = Convert.FromBase64String(partes[2]);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, sal, iter, HashAlgorithmName.SHA256, esperado.Length);
        return CryptographicOperations.FixedTimeEquals(hash, esperado);
    }
}
