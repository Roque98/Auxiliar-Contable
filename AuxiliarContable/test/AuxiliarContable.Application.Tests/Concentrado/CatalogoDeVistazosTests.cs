using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Concentrado;

/// <summary>El catálogo del «Vistazo rápido»: solo temas armados y cuentas del código agrupador.</summary>
public class CatalogoDeVistazosTests
{
    [Fact]
    public void Los_temas_suman_cuentas_que_existen_y_las_cuentas_del_catalogo_se_pueden_elegir()
    {
        CatalogoDeVistazos.Temas.Select(t => t.Clave).ShouldBeUnique();
        CatalogoDeVistazos.PorOmision.ShouldAllBe(c => CatalogoDeVistazos.Buscar(c) != null);
        foreach (var t in CatalogoDeVistazos.Temas)
        {
            t.Prefijos.ShouldAllBe(p => HojaContable.DelCatalogo(p.TrimStart('-')) != null, $"{t.Clave}");
        }

        var bancos = CatalogoDeVistazos.Buscar("cuenta:102.01")!;
        (bancos.Grupo, bancos.Deudora, bancos.DelAnio).ShouldBe((CatalogoDeVistazos.Tienes, true, false));
        CatalogoDeVistazos.Buscar("cuenta:401")!.DelAnio.ShouldBeTrue();
        CatalogoDeVistazos.Buscar("cuenta:205")!.Deudora.ShouldBeFalse();
        CatalogoDeVistazos.Buscar("cuenta:899").ShouldBeNull();
        CatalogoDeVistazos.Buscar("inventado").ShouldBeNull();
        CatalogoDeVistazos.DeCuentas().Count().ShouldBeGreaterThan(300);
    }
}
