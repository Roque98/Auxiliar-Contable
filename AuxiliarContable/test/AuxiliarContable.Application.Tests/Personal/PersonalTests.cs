using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Personal;

/// <summary>Personal y contratos de Mi negocio (Excel «Para claudio», 30-dic-2026).</summary>
public class PersonalTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 31);

    [Fact]
    public void La_curp_da_nacimiento_sexo_y_entidad()
    {
        var d = LectorDeCurp.Leer("GOMA850315HMSNRN09").ShouldNotBeNull();
        d.Nacimiento.ShouldBe(new DateOnly(1985, 3, 15));
        d.Sexo.ShouldBe("Hombre");
        d.Entidad.ShouldBe("Morelos");
        LectorDeCurp.Edad(d.Nacimiento, Hoy).ShouldBe(41);
    }

    [Fact]
    public void Una_letra_en_el_digito_17_es_del_2000_y_lo_que_no_es_curp_no_se_lee()
    {
        LectorDeCurp.Leer("LOPA050101MDFPRNA1").ShouldNotBeNull().Nacimiento.Year.ShouldBe(2005);
        LectorDeCurp.Leer("GOMA851315HMSNRN09").ShouldBeNull();
        LectorDeCurp.Leer("no es curp").ShouldBeNull();
    }

    [Theory]
    [InlineData(null, "prueba", "a_prueba")]
    [InlineData(null, "temporada", "determinado")]
    [InlineData(null, "indefinido", "indefinido")]
    [InlineData(null, null, "sin_dato")]
    [InlineData("2026-12-01", "indefinido", "baja")]
    [InlineData("2027-01-15", "indefinido", "indefinido")]
    public void La_situacion_sale_de_la_baja_y_del_tipo_de_contrato(string? baja, string? tipo, string esperada) =>
        SituacionDelPersonal.DeTrabajador(baja is null ? null : DateTime.Parse(baja), tipo, Hoy).ShouldBe(esperada);

    [Theory]
    [InlineData(null, "sin_fecha")]
    [InlineData("2026-12-30", "vencido")]
    [InlineData("2027-01-20", "por_vencer")]
    [InlineData("2027-06-30", "vigente")]
    public void La_vigencia_avisa_lo_que_vence_en_30_dias(string? fin, string esperada) =>
        SituacionDelPersonal.Vigencia(fin is null ? null : DateTime.Parse(fin), Hoy).ShouldBe(esperada);
}
