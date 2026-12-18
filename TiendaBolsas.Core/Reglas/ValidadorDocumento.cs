namespace TiendaBolsas.Core.Reglas;

public static class ValidadorDocumento
{
    /// <summary>RUC de ejemplo con el que se crea la base de datos hasta que el dueño ponga el suyo.</summary>
    public const string RucPendiente = "10000000001";

    public static bool EsDniValido(string? dni) =>
        !string.IsNullOrWhiteSpace(dni) && dni.Length == 8 && dni.All(char.IsDigit);

    /// <summary>Valida longitud, prefijo y dígito verificador del RUC.</summary>
    public static bool EsRucValido(string? ruc)
    {
        if (string.IsNullOrWhiteSpace(ruc) || ruc.Length != 11 || !ruc.All(char.IsDigit)) return false;
        var prefijo = ruc[..2];
        if (prefijo is not ("10" or "15" or "16" or "17" or "20")) return false;

        int[] pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        var suma = 0;
        for (var i = 0; i < 10; i++) suma += (ruc[i] - '0') * pesos[i];
        var digito = 11 - (suma % 11);
        if (digito == 10) digito = 0;
        else if (digito == 11) digito = 1;
        return digito == ruc[10] - '0';
    }
}
