using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>De la actividad de la constancia a la clase SCIAN 2023 de INEGI.</summary>
public class ClasificadorScianTests
{
    [Theory]
    [InlineData("Comercio al por menor en tiendas de abarrotes, ultramarinos y misceláneas", "461110")]
    [InlineData("COMERCIO AL POR MENOR EN FERRETERIAS Y TLAPALERIAS", "467111")]
    [InlineData("Servicios de contabilidad y auditoría", "541211")]
    [InlineData("Salones y clínicas de belleza y peluquerías", "812110")]
    [InlineData("Comercio al por menor de artículos de papelería", "465311")]
    public void Reconoce_los_nombres_del_sat(string actividad, string clase) =>
        ClasificadorScian.Mejor(actividad).ShouldNotBeNull().Codigo.ShouldBe(clase);

    [Theory]
    [InlineData("Asalariado")]
    [InlineData("Socio o accionista")]
    public void Lo_que_no_es_un_giro_no_tiene_clase(string actividad) => ClasificadorScian.Mejor(actividad).ShouldBeNull();

    [Fact]
    public void Lee_la_lista_del_perfil_con_porcentajes()
    {
        var s = ClasificadorScian.Sugerir(ClasificadorScian.Actividades(
            """["1 Servicios de contabilidad y auditoría 30 %","2 Comercio al por menor de artículos de papelería 70 % 01/03/2020"]"""));
        s.Count.ShouldBe(2);
        (s[0].Codigo, s[0].Porcentaje).ShouldBe(("465311", 70));
        s[1].Codigo.ShouldBe("541211");
        s[0].Actividad.ShouldBe("Comercio al por menor de artículos de papelería");
    }

    [Fact]
    public void El_catalogo_trae_todas_las_clases() => ClasificadorScian.Clases.Count.ShouldBe(1086);
}
