using TiendaBolsas.Core.Entidades;
using TiendaBolsas.Core.Enums;
using TiendaBolsas.Core.Reglas;

namespace TiendaBolsas.Tests;

public class ReglasTests
{
    private static readonly Presentacion Ciento = new() { Nombre = "Ciento", Factor = 100, PrecioMenor = 3.50m, PrecioMayor = 3.00m, CantidadMayor = 5 };

    [Theory]
    [InlineData(1, 3.50)]
    [InlineData(4, 3.50)]
    [InlineData(5, 3.00)]
    [InlineData(20, 3.00)]
    public void Precio_cambia_a_mayor_desde_la_cantidad_configurada(decimal cantidad, decimal esperado) =>
        Assert.Equal(esperado, CalculadoraPrecios.PrecioSegunCantidad(Ciento, cantidad));

    [Fact]
    public void Igv_se_desglosa_del_precio_final()
    {
        var t = CalculadoraImpuestos.Calcular(118m, true, 18m);
        Assert.Equal(100m, t.OpGravada);
        Assert.Equal(18m, t.Igv);
        Assert.Equal(118m, t.Total);
    }

    [Fact]
    public void NuevoRus_no_desglosa_igv()
    {
        var t = CalculadoraImpuestos.Calcular(50m, false, 18m);
        Assert.Equal(0m, t.Igv);
        Assert.Equal(50m, t.OpExonerada);
    }

    [Theory]
    [InlineData("20100070970", true)]
    [InlineData("20100070971", false)]
    [InlineData("12345678901", false)]
    [InlineData("2010007097", false)]
    public void Valida_ruc(string ruc, bool valido) => Assert.Equal(valido, ValidadorDocumento.EsRucValido(ruc));

    [Fact]
    public void Password_hash_verifica()
    {
        var h = PasswordHasher.Hash("secreto1");
        Assert.True(PasswordHasher.Verificar("secreto1", h));
        Assert.False(PasswordHasher.Verificar("otro", h));
    }

    [Fact]
    public void Factura_exige_ruc_y_regimen()
    {
        var config = new Configuracion { Regimen = RegimenTributario.Mype, ModoFacturacion = ModoFacturacion.Simulado };
        var conDni = new Cliente { Id = 5, TipoDocumento = TipoDocumentoIdentidad.Dni, NumeroDocumento = "12345678", Nombre = "X" };
        Assert.NotNull(ReglasComprobante.Validar(TipoComprobante.Factura, conDni, 10, config));

        var rus = new Configuracion { Regimen = RegimenTributario.NuevoRus, ModoFacturacion = ModoFacturacion.Simulado };
        var conRuc = new Cliente { Id = 6, TipoDocumento = TipoDocumentoIdentidad.Ruc, NumeroDocumento = "20100070970", Nombre = "Y" };
        Assert.NotNull(ReglasComprobante.Validar(TipoComprobante.Factura, conRuc, 10, rus));
        Assert.Null(ReglasComprobante.Validar(TipoComprobante.Factura, conRuc, 10, config));
    }

    [Fact]
    public void Boleta_mayor_a_700_exige_documento()
    {
        var config = new Configuracion { ModoFacturacion = ModoFacturacion.Simulado };
        var varios = new Cliente { Id = Cliente.ClienteVariosId, Nombre = "Varios" };
        Assert.Null(ReglasComprobante.Validar(TipoComprobante.Boleta, varios, 700, config));
        Assert.NotNull(ReglasComprobante.Validar(TipoComprobante.Boleta, varios, 700.01m, config));
    }

    [Theory]
    [InlineData(1250.50, "SON: MIL DOSCIENTOS CINCUENTA CON 50/100 SOLES")]
    [InlineData(100, "SON: CIEN CON 00/100 SOLES")]
    [InlineData(35.2, "SON: TREINTA Y CINCO CON 20/100 SOLES")]
    public void Monto_en_letras(decimal monto, string esperado) => Assert.Equal(esperado, ReglasComprobante.NumeroALetras(monto));
}

public class TextoTests
{
    [Theory]
    [InlineData("hermetica", true)]
    [InlineData("BOLSA 15x20", true)]
    [InlineData("bolsa rojo", false)]
    public void Busqueda_sin_tildes_y_por_palabras(string filtro, bool esperado) =>
        Assert.Equal(esperado, TiendaBolsas.Core.Reglas.Texto.Coincide(filtro, "Bolsa hermética 15x20", "Transparente"));
}
