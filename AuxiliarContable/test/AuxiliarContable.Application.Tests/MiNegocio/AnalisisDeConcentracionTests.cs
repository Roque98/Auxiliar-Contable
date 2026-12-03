using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Dependencia de pocos clientes o proveedores: HHI, principal, cinco principales y Pareto ABC.</summary>
public class AnalisisDeConcentracionTests
{
    [Fact]
    public void Un_solo_cliente_es_dependencia_total()
    {
        var r = AnalisisDeConcentracion.Calcular([("A", 1000m)])!;
        (r.Hhi, r.Nivel, r.Equivale, r.Principal, r.Cinco, r.Cuantos).ShouldBe((10000m, "alta", 1m, 100m, 100m, 1));
        r.Clases["A"].ShouldBe("A");
    }

    [Fact]
    public void Diez_iguales_es_dependencia_baja()
    {
        var r = AnalisisDeConcentracion.Calcular(Enumerable.Range(1, 10).Select(i => ($"R{i}", 100m)))!;
        (r.Hhi, r.Nivel, r.Equivale, r.Principal, r.Cinco).ShouldBe((1000m, "baja", 10m, 10m, 50m));
    }

    [Fact]
    public void Pareto_A_hasta_el_80_B_hasta_el_95_y_C_el_resto()
    {
        // 50, 30, 10, 5, 3, 2 (%); los ceros no cuentan
        var r = AnalisisDeConcentracion.Calcular([("F", 20m), ("A", 500m), ("B", 300m), ("C", 100m), ("D", 50m), ("E", 30m), ("Z", 0m)])!;
        r.Clases.ShouldBe(new Dictionary<string, string> { ["A"] = "A", ["B"] = "A", ["C"] = "B", ["D"] = "B", ["E"] = "C", ["F"] = "C" });
        // 2500 + 900 + 100 + 25 + 9 + 4
        (r.Hhi, r.Nivel, r.Principal, r.Cinco, r.Cuantos).ShouldBe((3538m, "alta", 50m, 98m, 6));
    }

    [Fact]
    public void Sin_importes_no_hay_resultado() => AnalisisDeConcentracion.Calcular([("A", 0m)]).ShouldBeNull();
}
