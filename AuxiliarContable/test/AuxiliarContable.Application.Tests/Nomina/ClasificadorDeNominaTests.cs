using System;
using System.Collections.Generic;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Nomina;

public class ClasificadorDeNominaTests
{
    private static readonly Guid Maria = Guid.NewGuid();
    private static readonly Guid Juan = Guid.NewGuid();

    private static readonly List<ClasificadorDeNomina.TrabajadorConocido> Trabajadores =
    [
        new(Maria, "María López Pérez", "LOPM800101AB1", null, "12345678901"),
        new(Juan, "Juan Gómez Ruiz", null, null, null),
    ];

    [Theory]
    [InlineData("Acuse IDSE alta.pdf", "imss")]
    [InlineData("SIPARE linea de captura dic.pdf", "imss")]
    [InlineData("cedula SUA bimestre 6.pdf", "imss")]
    [InlineData("aviso de retencion INFONAVIT.pdf", "infonavit")]
    [InlineData("cedula fonacot.pdf", "fonacot")]
    [InlineData("constancias DC-3 curso.pdf", "prevision_social")]
    [InlineData("lista de raya quincena 2.xlsx", "lft")]
    [InlineData("foto.jpg", "otros")]
    public void Reconoce_la_materia(string nombre, string materia)
    {
        ClasificadorDeNomina.Proponer(nombre, Trabajadores).Materia.ShouldBe(materia);
    }

    [Fact]
    public void Lo_de_un_trabajador_va_a_el_y_lo_de_todos_a_informacion_en_general()
    {
        ClasificadorDeNomina.Proponer("Incapacidad Maria Lopez.pdf", Trabajadores).Trabajadores.ShouldBe([Maria]);
        ClasificadorDeNomina.Proponer("Aviso NSS 12345678901", Trabajadores).Trabajadores.ShouldBe([Maria]);
        ClasificadorDeNomina.Proponer("Lista de raya semana 52.pdf", Trabajadores).Trabajadores.ShouldBeEmpty();
    }

    [Fact]
    public void La_propuesta_lleva_su_fundamento()
    {
        ClasificadorDeNomina.Proponer("acuse idse", Trabajadores).Fundamento.ShouldContain("LSS 15-I");
    }
}
