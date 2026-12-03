using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Ventas a gobierno: quién es ente público por el nombre y cuánto tarda en pagar contra el plazo de ley.</summary>
public class AnalisisDeGobiernoTests
{
    [Theory]
    [InlineData("MUNICIPIO DE CUERNAVACA MORELOS", "CMO010101AB1", "municipal")]
    [InlineData("H. AYUNTAMIENTO CONSTITUCIONAL DE JIUTEPEC", "AJI010101AB1", "municipal")]
    [InlineData("GOBIERNO DEL ESTADO DE MORELOS", "GEM010101AB1", "estatal")]
    [InlineData("PETROLEOS MEXICANOS", "PEM010101AB1", "paraestatal")]
    [InlineData("COMISION FEDERAL DE ELECTRICIDAD", "CFE010101AB1", "paraestatal")]
    [InlineData("INSTITUTO MEXICANO DEL SEGURO SOCIAL", "IMS010101AB1", "federal")]
    [InlineData("SISTEMA PARA EL DESARROLLO INTEGRAL DE LA FAMILIA DEL ESTADO DE MORELOS", "DIF010101AB1", "estatal")]
    public void Reconoce_entes_publicos(string nombre, string rfc, string nivel) => AnalisisDeGobierno.NivelDe(nombre, rfc).ShouldBe(nivel);

    [Theory]
    [InlineData("ABARROTES EL MUNICIPAL", "PEPJ800101AB1")]     // persona física: nunca
    [InlineData("CONSTRUCTORA DEL SUR SA DE CV", "CSU010101AB1")]
    [InlineData("FUNDACION AYUDA AC", "FAY010101AB1")]
    public void Lo_privado_no(string nombre, string rfc) => AnalisisDeGobierno.NivelDe(nombre, rfc).ShouldBeNull();

    [Fact]
    public void Porcentaje_dias_contra_la_ley_y_lo_declarado_manda()
    {
        var r = AnalisisDeGobierno.Calcular(
        [
            new("CMO010101AB1", "MUNICIPIO DE CUERNAVACA", 400_000m, 150_000m, 100_000m, 95, null),
            new("CSU010101AB1", "CONSTRUCTORA DEL SUR SA DE CV", 300_000m, 0m, 0m, 30, null),
            new("UPE010101AB1", "UNIVERSIDAD PRIVADA DEL ESTADO", 100_000m, 0m, 0m, 15, "no"),   // el despacho dijo que no
            new("ORG010101AB1", "ORGANISMO X", 200_000m, 50_000m, 0m, 45, "estatal"),          // el despacho dijo que sí
        ], ventasDelAnio: 1_000_000m, obra: false).ShouldNotBeNull();
        (r.Ventas, r.Porcentaje, r.Saldo, r.Vencido, r.PlazoDeLey).ShouldBe((600_000m, 60m, 200_000m, 100_000m, 24));
        r.DiasPromedio.ShouldBe(78);                           // (95×400 + 45×200) / 600
        r.PorNivel["municipal"].ShouldBe(40m);
        r.Clientes[0].DiasDeMas.ShouldBe(71);
        r.Clientes[1].Declarado.ShouldBeTrue();

        AnalisisDeGobierno.Calcular([new("CSU010101AB1", "CONSTRUCTORA DEL SUR", 1m, 0, 0, 1, null)], 1m, obra: true).ShouldBeNull();
    }
}
