using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;

namespace TiendaBolsas.Core.Reglas;

public static class ReglasComprobante
{
    /// <summary>Monto desde el cual la boleta debe identificar al comprador.</summary>
    public const decimal MontoBoletaRequiereDni = 700m;

    public static string? Validar(TipoComprobante tipo, Cliente cliente, decimal total, Configuracion config)
    {
        if (tipo != TipoComprobante.NotaVenta && !config.EmiteElectronicos)
            return "La facturación electrónica no está activada. Por ahora solo puedes emitir notas de venta; " +
                   "configura tu proveedor (OSE/PSE) en Configuración para emitir boletas y facturas.";
        switch (tipo)
        {
            case TipoComprobante.Factura:
                if (config.Regimen == RegimenTributario.NuevoRus)
                    return "Tu régimen tributario (Nuevo RUS) no permite emitir facturas.";
                if (cliente.TipoDocumento != TipoDocumentoIdentidad.Ruc || !ValidadorDocumento.EsRucValido(cliente.NumeroDocumento))
                    return "Para emitir factura el cliente debe tener un RUC válido.";
                break;
            case TipoComprobante.Boleta:
                if (total > MontoBoletaRequiereDni && (cliente.EsVarios || string.IsNullOrWhiteSpace(cliente.NumeroDocumento)))
                    return $"Las boletas mayores a S/ {MontoBoletaRequiereDni:N2} deben identificar al cliente (DNI).";
                break;
        }
        return null;
    }

    /// <summary>Cadena del código QR según formato SUNAT.</summary>
    public static string CadenaQr(Configuracion config, Venta venta)
    {
        var tipo = venta.TipoComprobante == TipoComprobante.Factura ? "01" : "03";
        var tipoDoc = venta.Cliente is null ? "-" : ((int)venta.Cliente.TipoDocumento).ToString();
        var numDoc = venta.Cliente?.NumeroDocumento ?? "-";
        return $"{config.Ruc}|{tipo}|{venta.Serie}|{venta.Numero}|{venta.Igv:0.00}|{venta.Total:0.00}|{venta.Fecha:yyyy-MM-dd}|{tipoDoc}|{numDoc}|{venta.Comprobante?.Hash}|";
    }

    public static string NumeroALetras(decimal monto)
    {
        var entero = (long)Math.Floor(monto);
        var centimos = (int)Math.Round((monto - entero) * 100);
        return $"SON: {Letras(entero).Trim().ToUpperInvariant()} CON {centimos:00}/100 SOLES";
    }

    private static string Letras(long n)
    {
        if (n == 0) return "cero";
        string[] u = ["", "uno", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez",
            "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve", "veinte",
            "veintiuno", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis", "veintisiete", "veintiocho", "veintinueve"];
        string[] d = ["", "", "", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa"];
        string[] c = ["", "ciento", "doscientos", "trescientos", "cuatrocientos", "quinientos", "seiscientos", "setecientos", "ochocientos", "novecientos"];

        if (n >= 1_000_000)
        {
            var mill = n / 1_000_000;
            var resto = n % 1_000_000;
            return (mill == 1 ? "un millón" : Letras(mill) + " millones") + (resto > 0 ? " " + Letras(resto) : "");
        }
        if (n >= 1000)
        {
            var miles = n / 1000;
            var resto = n % 1000;
            return (miles == 1 ? "mil" : Letras(miles) + " mil") + (resto > 0 ? " " + Letras(resto) : "");
        }
        if (n == 100) return "cien";
        if (n > 100) return c[n / 100] + (n % 100 > 0 ? " " + Letras(n % 100) : "");
        if (n < 30) return u[n];
        return d[n / 10] + (n % 10 > 0 ? " y " + u[n % 10] : "");
    }
}
