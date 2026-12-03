using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Compras y ventas en otra moneda, la posición y cuánto movería el margen un 10 % del tipo de cambio.</summary>
public class AnalisisCambiarioTests
{
    private static AnalisisCambiario.Renglon C(string moneda, decimal importe, decimal tc = 1) => new(false, moneda, importe, tc);
    private static AnalisisCambiario.Renglon V(string moneda, decimal importe, decimal tc = 1) => new(true, moneda, importe, tc);

    [Fact]
    public void Solo_pesos_no_hay_exposicion() => AnalisisCambiario.Calcular([C("MXN", 1000), V("", 2000)]).ShouldBeNull();

    [Fact]
    public void Compra_en_dolares_y_vende_en_pesos()
    {
        // Compra 1,000 USD a 18 y 1,000 USD a 20 (38,000 pesos) más 2,000 pesos; vende 100,000 pesos
        var r = AnalisisCambiario.Calcular([C("usd", 1000, 18), C("USD", 1000, 20), C("MXN", 2000), V("MXN", 100000)])!;
        (r.ComprasPesos, r.VentasPesos, r.PorcentajeDeCompras, r.PorcentajeDeVentas).ShouldBe((40000m, 100000m, 95m, 0m));
        var usd = r.Monedas.ShouldHaveSingleItem();
        (usd.Moneda, usd.ComprasOriginal, usd.ComprasPesos, usd.TipoDeCambioPromedio, usd.Posicion).ShouldBe(("USD", 2000m, 38000m, 19m, -2000m));
        usd.Sensibilidad.ShouldBe(-3800m);       // −2,000 USD × 19 × 10 %: si el dólar sube 10 %, el costo sube 3,800 pesos
    }

    [Fact]
    public void Exportador_con_posicion_a_favor()
    {
        var r = AnalisisCambiario.Calcular([V("USD", 5000, 20), C("USD", 1000, 20), C("EUR", 100, 22)])!;
        r.Monedas.Select(m => m.Moneda).ShouldBe(["USD", "EUR"]);
        (r.Monedas[0].Posicion, r.Monedas[0].Sensibilidad).ShouldBe((4000m, 8000m));
        r.PorcentajeDeVentas.ShouldBe(100m);
    }
}
