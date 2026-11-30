using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de resultados sale de las cuentas 4 a 7 del código agrupador, con la estructura de la NIF B-3 por función:
/// ventas netas, costo, utilidad bruta, gastos, otros, operación, financiamiento, antes de impuestos, impuestos y neta.
/// </summary>
public class EstadoDeResultadosTests
{
    [Fact]
    public void Cada_rubro_cae_en_su_renglon_de_la_B3()
    {
        EstadoDeResultados.RenglonDe("401").ShouldBe("ingresos");
        EstadoDeResultados.RenglonDe("402").ShouldBe("ingresos");      // devoluciones: restan de las ventas
        EstadoDeResultados.RenglonDe("503").ShouldBe("costo");
        EstadoDeResultados.RenglonDe("604").ShouldBe("costo");         // gastos de fabricación: costo de producción
        EstadoDeResultados.RenglonDe("605").ShouldBe("costo");
        EstadoDeResultados.RenglonDe("607").ShouldBe("gastos");        // PTU: dentro de costos y gastos (D-3), no en otros
        EstadoDeResultados.RenglonDe("613").ShouldBe("gastos");
        EstadoDeResultados.RenglonDe("505").ShouldBe("otros");
        EstadoDeResultados.RenglonDe("403").ShouldBe("otros");
        EstadoDeResultados.RenglonDe("701").ShouldBe("rif");
        EstadoDeResultados.RenglonDe("609").ShouldBe("participacion");
        EstadoDeResultados.RenglonDe("611").ShouldBe("impuestos");
        EstadoDeResultados.RenglonDe("699").ShouldBe("gastos");        // fuera de la tabla: por su primer dígito
        EstadoDeResultados.Conocido("699").ShouldBeFalse();
    }

    [Fact]
    public void Mes_y_acumulado_con_la_apertura_del_ejercicio()
    {
        var movs = new List<(int, string, decimal, decimal)>
        {
            (202601, "401.01", 0, 1000), (202603, "401.01", 0, 5000), (202603, "501.01", 3000, 0),
            (202512, "401.01", 0, 99999),                                       // otro año: no entra
            (202604, "401.01", 0, 7777),                                        // después del corte: no entra
            (202603, "102.01", 6000, 0),                                        // de balance: no entra
        };
        var r = EstadoDeResultados.Calcular(movs, 2026, 3, [("601.84", 400m, 0m)]);
        r.Keys.Order().ShouldBe(["401.01", "501.01", "601.84"]);
        (r["401.01"].DelMes, r["401.01"].Acumulado).ShouldBe((5000m, 6000m));
        (r["501.01"].DelMes, r["501.01"].Acumulado).ShouldBe((-3000m, -3000m));
        (r["601.84"].DelMes, r["601.84"].Acumulado).ShouldBe((0m, -400m));
    }

    [Fact]
    public void Niveles_de_utilidad()
    {
        // Efecto en la utilidad (haber − debe) de cada renglón
        var n = EstadoDeResultados.Utilidades(new Dictionary<string, decimal>
        {
            ["ingresos"] = 100000, ["costo"] = -60000, ["gastos"] = -25000, ["otros"] = 1000, ["rif"] = -2000, ["participacion"] = 500, ["impuestos"] = -4350,
        });
        n.ShouldBe(new EstadoDeResultados.Niveles(100000, 40000, 16000, 14500, 10150));
    }

    [Fact]
    public void Los_renglones_van_en_el_orden_de_la_B3()
    {
        EstadoDeResultados.Renglones.Select(r => r.Clave).ShouldBe(["ingresos", "costo", "gastos", "otros", "rif", "participacion", "impuestos"]);
        EstadoDeResultados.Renglones.Where(r => !r.Acreedor).Select(r => r.Clave).ShouldBe(["costo", "gastos", "impuestos"]);
    }
}
