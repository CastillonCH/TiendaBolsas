using TiendaBolsas.Core.Entidades;

namespace TiendaBolsas.Core.Reglas;

/// <summary>Reglas de precio por menor / por mayor.</summary>
public static class CalculadoraPrecios
{
    public static decimal PrecioSegunCantidad(Presentacion p, decimal cantidad)
    {
        if (p.CantidadMayor > 0 && p.PrecioMayor > 0 && cantidad >= p.CantidadMayor)
            return p.PrecioMayor;
        return p.PrecioMenor;
    }

    public static bool EsPrecioMayor(Presentacion p, decimal cantidad) =>
        p.CantidadMayor > 0 && p.PrecioMayor > 0 && cantidad >= p.CantidadMayor;

    public static decimal Redondear(decimal monto) => Math.Round(monto, 2, MidpointRounding.AwayFromZero);
}

public readonly record struct Totales(decimal OpGravada, decimal OpExonerada, decimal Igv, decimal Total);

/// <summary>Los precios de venta incluyen IGV (precio de mostrador).</summary>
public static class CalculadoraImpuestos
{
    public static Totales Calcular(decimal totalConIgv, bool afectoIgv, decimal porcentajeIgv)
    {
        totalConIgv = CalculadoraPrecios.Redondear(totalConIgv);
        if (!afectoIgv || porcentajeIgv <= 0)
            return new Totales(0, totalConIgv, 0, totalConIgv);

        var gravada = CalculadoraPrecios.Redondear(totalConIgv / (1 + porcentajeIgv / 100m));
        var igv = totalConIgv - gravada;
        return new Totales(gravada, 0, igv, totalConIgv);
    }

    public static decimal ValorSinIgv(decimal precioConIgv, decimal porcentajeIgv) =>
        Math.Round(precioConIgv / (1 + porcentajeIgv / 100m), 6, MidpointRounding.AwayFromZero);
}
