using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>El nombre que escribe el cliente contra el de la factura: sin S.A. de C.V., sin «los», con errores de dedo.</summary>
public class ParecidoDeNombresTests
{
    [Theory]
    [InlineData("Alcatraces", "LOS ALCATRACES SA DE CV", 1)]
    [InlineData("alcatraces s.a.", "Los Alcatraces, S.A. de C.V.", 1)]
    [InlineData("Ferretería López", "FERRETERIA LOPEZ S DE RL DE CV", 1)]
    public void El_mismo_nombre_aunque_cambie_la_forma(string escrito, string factura, double esperado) =>
        ParecidoDeNombres.Parecido(escrito, factura).ShouldBe(esperado);

    [Fact]
    public void Errores_de_dedo_y_nombres_cortados_se_parecen_pero_lo_distinto_no()
    {
        ParecidoDeNombres.Parecido("Alcatrases", "LOS ALCATRACES SA DE CV").ShouldBeGreaterThan(0.85);
        ParecidoDeNombres.Parecido("Harinera", "HARINERA DEL CENTRO SA DE CV").ShouldBeInRange(0.8, 0.9);
        ParecidoDeNombres.Parecido("Alcatraces", "GASOLINERA EL SOL SA DE CV").ShouldBe(0);
        ParecidoDeNombres.Parecido("", "X").ShouldBe(0);
    }

    [Fact]
    public void Se_da_por_hecho_solo_si_es_claro()
    {
        var terceros = new[] { ("ALC010101AB1", "LOS ALCATRACES SA DE CV"), ("GSO010101AB1", "GASOLINERA EL SOL SA DE CV") };
        var uno = ParecidoDeNombres.Buscar("alcatraces", terceros);
        uno.ShouldHaveSingleItem().Rfc.ShouldBe("ALC010101AB1");
        ParecidoDeNombres.EsSeguro(uno).ShouldBeTrue();

        var dos = ParecidoDeNombres.Buscar("Harinera", [("HDC010101AB1", "HARINERA DEL CENTRO SA DE CV"), ("HLE010101AB1", "HARINERA LA ESPIGA SA DE CV")]);
        dos.Count.ShouldBe(2);
        ParecidoDeNombres.EsSeguro(dos).ShouldBeFalse();      // hay que preguntar cuál
    }

    [Fact]
    public void La_constancia_da_rfc_nombre_regimen_y_codigo_postal()
    {
        var moral = ConstanciaDeTercero.DelTexto(
            "CÉDULA DE IDENTIFICACIÓN FISCAL RFC: ALC010101AB1 Denominación/Razón Social: LOS ALCATRACES Régimen Capital: SOCIEDAD ANONIMA DE CAPITAL VARIABLE "
            + "Nombre Comercial: Fecha inicio de operaciones: 01 DE ENERO DE 2001 Código Postal:62000 Tipo de Vialidad: CALLE "
            + "Regímenes: Régimen Fecha Inicio Fecha Fin Régimen General de Ley Personas Morales 01/01/2001")!;
        moral.ShouldBe(new ConstanciaDeTercero.Datos("ALC010101AB1", "LOS ALCATRACES", "Régimen General de Ley Personas Morales", "62000"));

        var fisica = ConstanciaDeTercero.DelTexto("RFC: LOPJ800101AB1 CURP: X Nombre (s): JUAN Primer Apellido: LOPEZ Segundo Apellido: PEREZ Fecha inicio de operaciones: 01")!;
        (fisica.Rfc, fisica.Nombre).ShouldBe(("LOPJ800101AB1", "JUAN LOPEZ PEREZ"));

        ConstanciaDeTercero.DelTexto("Un PDF cualquiera sin RFC").ShouldBeNull();
        ConstanciaDeTercero.Leer([1, 2, 3]).ShouldBeNull();
    }
}
