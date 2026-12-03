using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Permisos;

/// <summary>La lista de permisos de un negocio por su domicilio y su actividad.</summary>
public class PermisosAppServiceTests
{
    [Fact]
    public void Un_restaurante_en_cuernavaca()
    {
        var d = PermisosAppService.Armar("COL. CENTRO, Municipio o Delegación: CUERNAVACA, Entidad Federativa: MORELOS",
            "Restaurantes con servicio de preparación de tacos y tortas", null, null);
        (d.Cubierto, d.Municipio, d.MunicipioDelDomicilio, d.Giro).ShouldBe((true, "Cuernavaca", true, "RESTAURANTE"));
        d.Municipales.First().Clave.ShouldBe("M-FUNC");
        d.Municipales.First().SinCuota.ShouldBeTrue();                                  // sin cuota en la Ley de Ingresos de Cuernavaca
        var pc = d.Municipales.Single(p => p.Clave == "M-PC");
        (pc.UmaMin, pc.UmaMax).ShouldBe((5m, 25m));
        pc.PesosMin.ShouldBe(System.Math.Round(5m * d.Uma, 0));
        var alc = d.Municipales.Single(p => p.Clave == "M-ALC");
        (alc.UmaMin, alc.SoloSiVendeAlcohol).ShouldBe((120m, true));
        d.Estatales.Select(e => e.Clave).ShouldContain("E12");                         // programa interno de protección civil: todos
    }

    [Fact]
    public void Fuera_de_morelos_pide_el_municipio_y_se_puede_elegir_otro_giro()
    {
        var fuera = PermisosAppService.Armar("Guadalajara, Jalisco", "Servicios de contabilidad y auditoría", null, null);
        fuera.Cubierto.ShouldBeFalse();
        fuera.Nota.ShouldNotBeNull().ShouldContain("Morelos");

        var elegido = PermisosAppService.Armar("Guadalajara, Jalisco", "Servicios de contabilidad y auditoría", "BAR", "17011");
        (elegido.Cubierto, elegido.Municipio, elegido.Giro, elegido.Actividad).ShouldBe((true, "Jiutepec", "BAR", null));
        elegido.Municipales.Single(p => p.Clave == "M-ALC").SoloSiVendeAlcohol.ShouldBeFalse();  // un bar siempre vende alcohol
    }
}
