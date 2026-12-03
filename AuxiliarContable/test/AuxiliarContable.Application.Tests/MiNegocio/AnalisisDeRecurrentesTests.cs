using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Gastos que se repiten cada mes con el mismo proveedor y casi por lo mismo: suelen ser un contrato.</summary>
public class AnalisisDeRecurrentesTests
{
    private static AnalisisDeRecurrentes.Factura F(string rfc, string fecha, decimal importe, string concepto = "Servicio") =>
        new(rfc, "Proveedor " + rfc, DateOnly.Parse(fecha), importe, concepto);

    [Fact]
    public void Tres_meses_por_casi_lo_mismo_es_recurrente()
    {
        var r = AnalisisDeRecurrentes.Buscar(
        [
            F("AAA010101AAA", "2026-08-01", 10000m, "Vigilancia"),
            F("aaa010101aaa", "2026-09-01", 10000m, "Vigilancia"),
            F("AAA010101AAA", "2026-10-02", 10500m, "Vigilancia"), // 5 % más: sigue siendo el mismo servicio
            F("AAA010101AAA", "2026-11-01", 25000m, "Extra"),      // un mes fuera de lo normal no cuenta como recurrente
        ]);
        var x = r.ShouldHaveSingleItem();
        (x.Meses, x.ImporteTipico, x.TotalDelPeriodo, x.PrimerMes, x.UltimoMes, x.Concepto)
            .ShouldBe((3, 10250m, 55500m, "2026-08", "2026-10", "Vigilancia"));
    }

    [Fact]
    public void Compras_que_varian_mucho_o_son_chicas_no_cuentan()
    {
        AnalisisDeRecurrentes.Buscar(
        [
            F("BBB010101BBB", "2026-08-01", 5000m),
            F("BBB010101BBB", "2026-09-01", 9000m),
            F("BBB010101BBB", "2026-10-01", 14000m), // compras de insumo que suben y bajan
            F("CCC010101CCC", "2026-08-01", 300m),
            F("CCC010101CCC", "2026-09-01", 300m),
            F("CCC010101CCC", "2026-10-01", 300m),   // menos de 500 al mes: ruido
            F("DDD010101DDD", "2026-09-01", 8000m),
            F("DDD010101DDD", "2026-10-01", 8000m),  // solo dos meses
        ]).ShouldBeEmpty();
    }

    [Fact]
    public void Varias_facturas_en_un_mes_se_suman()
    {
        var r = AnalisisDeRecurrentes.Buscar(
        [
            F("EEE010101EEE", "2026-08-01", 3000m), F("EEE010101EEE", "2026-08-15", 3000m),
            F("EEE010101EEE", "2026-09-01", 3000m), F("EEE010101EEE", "2026-09-15", 3000m),
            F("EEE010101EEE", "2026-10-01", 6000m),
        ]);
        r.ShouldHaveSingleItem().ImporteTipico.ShouldBe(6000m);
    }
}
