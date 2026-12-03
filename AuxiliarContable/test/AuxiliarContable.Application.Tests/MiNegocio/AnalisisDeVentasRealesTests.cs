using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Ventas sin inflación: los últimos doce meses contra los doce anteriores, en pesos del último INPC.</summary>
public class AnalisisDeVentasRealesTests
{
    private static Dictionary<int, decimal> Meses(int desde, int cuantos, System.Func<int, decimal> valor) =>
        Enumerable.Range(0, cuantos).ToDictionary(i => AnalisisDeVentasReales.Clave(desde, i), valor);

    [Fact]
    public void Vender_lo_mismo_con_inflacion_es_caer()
    {
        // 2025: INPC 100; 2026: INPC 105. Ventas iguales en pesos los dos años.
        var inpc = Meses(202501, 24, i => i < 12 ? 100m : 105m);
        var ventas = Meses(202501, 24, _ => 10_000m);
        var r = AnalisisDeVentasReales.Calcular(ventas, inpc, 202612).ShouldNotBeNull();
        (r.CrecimientoNominal, r.Inflacion).ShouldBe((0m, 5m));
        r.CrecimientoReal.ShouldBe(-4.8m);       // 100/105 − 1
        r.Estado.ShouldBe(AnalisisDeVentasReales.Cayendo);
        r.Meses.Count.ShouldBe(24);
    }

    [Fact]
    public void Vender_diez_por_ciento_mas_con_cinco_de_inflacion_es_crecer()
    {
        var inpc = Meses(202501, 24, i => i < 12 ? 100m : 105m);
        var ventas = Meses(202501, 24, i => i < 12 ? 10_000m : 11_000m);
        var r = AnalisisDeVentasReales.Calcular(ventas, inpc, 202612).ShouldNotBeNull();
        (r.CrecimientoNominal, r.CrecimientoReal, r.Estado).ShouldBe((10m, 4.8m, AnalisisDeVentasReales.Creciendo));
    }

    [Fact]
    public void El_mes_sin_indice_publicado_usa_el_ultimo_y_faltan_meses_no_compara()
    {
        var inpc = Meses(202501, 23, _ => 100m);          // diciembre de 2026 todavía sin publicar
        var ventas = Meses(202501, 24, _ => 10_000m);
        var r = AnalisisDeVentasReales.Calcular(ventas, inpc, 202612).ShouldNotBeNull();
        (r.MesDelIndice, r.CrecimientoReal, r.Estado).ShouldBe((202611, 0m, AnalisisDeVentasReales.Estancado));

        AnalisisDeVentasReales.Calcular(Meses(202601, 12, _ => 10_000m), inpc, 202612).ShouldBeNull(); // un solo año
    }
}
