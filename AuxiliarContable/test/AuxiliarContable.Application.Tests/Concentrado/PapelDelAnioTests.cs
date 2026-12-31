using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Concentrado;

/// <summary>El papel de trabajo del año: un renglón por concepto y una columna por mes; acumulativo o definitivo.</summary>
public class PapelDelAnioTests
{
    private static MesDeImpuestos Mes(int mes, string metodo, decimal ingresos, decimal iva) => new()
    {
        Periodo = $"2027-{mes:00}",
        Metodo = metodo,
        RenglonesIsr = [new RenglonDelPapel { Concepto = "Ingresos acumulados", Importe = ingresos, Detalle = "ingresos" }],
        RenglonesIva = [new RenglonDelPapel { Concepto = "IVA cobrado", Importe = iva }],
    };

    [Fact]
    public void Junta_los_meses_por_concepto_y_el_isr_del_106_acumula()
    {
        var meses = new List<MesDeImpuestos> { Mes(1, "art. 106", 100, 16), Mes(3, "art. 106", 300, 32) };
        var papel = ConcentradoAppService.PapelDelAnio(meses, 2027, 3);

        var isr = papel.Single(p => p.Clave == "isr");
        isr.Acumulativo.ShouldBeTrue();
        isr.Filas.Single().Importes.ShouldBe([100m, null, 300m]);
        isr.Filas.Single().Detalle.ShouldBe("ingresos");
        papel.Single(p => p.Clave == "iva").Acumulativo.ShouldBeFalse();
        papel.ShouldNotContain(p => p.Clave == "ieps");
    }

    [Fact]
    public void Resico_es_mensual_definitivo()
    {
        var papel = ConcentradoAppService.PapelDelAnio([Mes(1, "art. 113-E", 50, 8)], 2027, 1);
        papel.Single(p => p.Clave == "isr").Acumulativo.ShouldBeFalse();
    }
}
