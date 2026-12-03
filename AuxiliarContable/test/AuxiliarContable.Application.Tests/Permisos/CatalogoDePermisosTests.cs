using Shouldly;
using Xunit;

namespace AuxiliarContable.Permisos;

/// <summary>El catálogo de permisos de Morelos: giro por la actividad y municipio por el domicilio.</summary>
public class CatalogoDePermisosTests
{
    [Fact]
    public void Trae_los_36_municipios_y_los_39_giros()
    {
        CatalogoDePermisos.Morelos.Municipios.Count.ShouldBe(36);
        CatalogoDePermisos.Morelos.Giros.Count.ShouldBe(39);
        CatalogoDePermisos.Morelos.Uma.ShouldBeGreaterThan(100m);
    }

    [Theory]
    [InlineData("Comercio al por menor en tiendas de abarrotes, ultramarinos y misceláneas", "ABARROTES")]
    [InlineData("Restaurantes con servicio de preparación de tacos y tortas", "RESTAURANTE")]
    [InlineData("Servicios de contabilidad y auditoría", "OFICINA")]
    [InlineData("Salones y clínicas de belleza y peluquerías", "ESTETICA")]
    [InlineData("Comercio al por menor de artículos de papelería", "PAPELERIA")]
    [InlineData("Edificación de vivienda unifamiliar", "SERVICIO")]
    public void Adivina_el_giro(string actividad, string giro) => CatalogoDePermisos.GiroDe(actividad).ShouldNotBeNull().Clave.ShouldBe(giro);

    [Theory]
    [InlineData("AV. MORELOS 12, COL. CENTRO, Municipio o Delegación: CUERNAVACA, Entidad Federativa: MORELOS", "Cuernavaca")]
    [InlineData("calle 5, colonia Tres de Mayo, Emiliano Zapata, Morelos", "Emiliano Zapata")]
    [InlineData("Jiutepec, Mor.", "Jiutepec")]
    public void Encuentra_el_municipio_en_el_domicilio(string domicilio, string municipio) =>
        CatalogoDePermisos.MunicipioDe(domicilio).ShouldNotBeNull().Nombre.ShouldBe(municipio);

    [Fact]
    public void Busca_por_clave_inegi_o_nombre()
    {
        CatalogoDePermisos.Buscar("17007").ShouldNotBeNull().Nombre.ShouldBe("Cuernavaca");
        CatalogoDePermisos.Buscar("cuernavaca").ShouldNotBeNull().Inegi.ShouldBe("17007");
        CatalogoDePermisos.Buscar("Guadalajara").ShouldBeNull();
    }
}
