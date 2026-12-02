using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Los temas de «Mi negocio» y la lectura de la revisión de lo nuevo.</summary>
public class TemasDelNegocioTests
{
    [Fact]
    public void Los_temas_existen_y_las_cuentas_del_catalogo_tambien()
    {
        TemasDelNegocio.Recomendados.Select(t => t.Clave).ShouldBeUnique();
        TemasDelNegocio.Buscar("acreedores")!.Seccion.ShouldBe("Pasivo");
        TemasDelNegocio.Buscar("cuenta:205")!.Nombre.ShouldStartWith("205 · Acreedores diversos");
        TemasDelNegocio.Buscar("cuenta:205.01").ShouldBeNull();      // solo primer nivel
        TemasDelNegocio.Buscar("cuenta:999").ShouldBeNull();
        TemasDelNegocio.Buscar("otra").ShouldBeNull();
        TemasDelNegocio.NombreDe("nuevo").ShouldBe("Nuevo");
        TemasDelNegocio.DelCodigoAgrupador().ShouldAllBe(t => t.Cuenta![0] != '8');
        // Toda cuenta sugerida existe en el código agrupador
        TemasDelNegocio.Recomendados.Where(t => t.Cuenta != null).ShouldAllBe(t => Concentrado.HojaContable.DelCatalogo(t.Cuenta!) != null);
    }

    [Fact]
    public void La_revision_se_lee_aunque_venga_con_texto_alrededor_y_la_cuenta_se_valida()
    {
        RevisorDeLoQueCuenta.Leer("no sé").ShouldBeNull();
        RevisorDeLoQueCuenta.Leer("{\"estado_financiero\":\"x\"}").ShouldBeNull();      // sin que_es
        var r = RevisorDeLoQueCuenta.Leer("Claro:\n```json\n{\"que_es\":\"Un préstamo.\",\"estado_financiero\":\"Estado de situación financiera\",\"seccion\":\"Pasivo a corto plazo\",\"cuenta\":\"205.01\",\"como_conciliar\":\"Pagarés.\"}\n```")!;
        RevisorDeLoQueCuenta.Componer(r).ShouldBe(("Un préstamo. Al conciliar: Pagarés.", "Estado de situación financiera · Pasivo a corto plazo · 205 Acreedores diversos a corto plazo", "205"));
        RevisorDeLoQueCuenta.Componer(r with { Cuenta = "999", EstadoFinanciero = "Ninguno", Seccion = null, ComoConciliar = "" })
            .ShouldBe(("Un préstamo.", null, null));
    }
}
