using System.Collections.Generic;
using AuxiliarContable.MiNegocio;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Entes;

public class TratoFiscalTests
{
    [Fact]
    public void El_activo_fijo_se_deprecia_y_el_69B_definitivo_no_tiene_efecto()
    {
        TratoFiscal.De("activo_fijo").Isr.ShouldContain("deprecia");
        TratoFiscal.De("activo_fijo").Fundamento.ShouldContain("LISR 25-IV");
        TratoFiscal.De("gasto", "grave").Fundamento.ShouldBe("CFF 69-B");
        TratoFiscal.De("desconocido").Isr.ShouldStartWith("Revisar");
    }

    [Fact]
    public void La_mezcla_lleva_cuentas_importe_y_trato()
    {
        var mezcla = MiNegocioAppService.Mezcla(
            new Dictionary<string, decimal> { ["insumo"] = 500, ["gasto"] = 450, ["activo_fijo"] = 50 },
            new Dictionary<string, HashSet<string>> { ["gasto"] = ["601.84"] });
        mezcla.Count.ShouldBe(3);
        mezcla[0].Tipo.ShouldBe("insumo");
        mezcla[0].Porcentaje.ShouldBe(50m);
        mezcla[1].Importe.ShouldBe(450m);
        mezcla[1].Cuentas.ShouldHaveSingleItem().ShouldStartWith("601.84");
        mezcla[2].Iva.ShouldContain("completo");
    }
}
