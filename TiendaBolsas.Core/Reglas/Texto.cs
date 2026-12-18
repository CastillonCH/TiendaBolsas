using System.Globalization;
using System.Text;

namespace TiendaBolsas.Core.Reglas;

public static class Texto
{
    /// <summary>Minúsculas y sin tildes: "Hermética" encuentra "hermetica".</summary>
    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var sb = new StringBuilder(texto.Length);
        foreach (var c in texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Cada palabra buscada debe aparecer en algún campo: "bolsa 16x24 blanco".</summary>
    public static bool Coincide(string filtro, params string?[] campos)
    {
        var palabras = Normalizar(filtro).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (palabras.Length == 0) return true;
        var texto = Normalizar(string.Join(' ', campos));
        return palabras.All(texto.Contains);
    }
}
