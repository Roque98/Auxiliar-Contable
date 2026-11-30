using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.Concentrado;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Las notas salen de los cuatro estados: cada NIF del balance con su integración y comparativo, y lo que falta completar.</summary>
public class NotasDeLosEstadosTests
{
    [Fact]
    public void Integra_cada_rubro_con_su_comparativo_y_deja_lo_que_falta()
    {
        var rubro = new RubroContableDto { Clave = "115", Nombre = "Inventario", Saldo = 8000, SaldoAnterior = 5000 };
        var b = new BalanceGeneralDto
        {
            Anio = 2026, Mes = 6, HayContabilidad = true, HayAnterior = true, Anterior = "31/12/2025", Capital = 8000, CapitalAnterior = 5000,
            Secciones =
            [
                new SeccionDelBalanceDto
                {
                    Clave = "activo", Rubros = [rubro],
                    Grupos = [new GrupoDelBalanceDto { Nombre = "Activo a corto plazo", Normas = [new NormaDelBalanceDto { Clave = "C-4", Nombre = "Inventarios", Saldo = 8000, SaldoAnterior = 5000, Rubros = [rubro] }] }],
                },
                new SeccionDelBalanceDto { Clave = "capital", Rubros = [new RubroContableDto { Clave = "301", Nombre = "Capital social", Saldo = 8000, SaldoAnterior = 5000 }] },
            ],
            Avisos = ["Revisa esto."],
        };
        var e = new EstadoDeResultadosDto { Anio = 2026, Mes = 6, Renglones = [new RenglonDeResultadosDto { Clave = "impuestos", Nombre = "Impuestos a la utilidad", Resta = true, Acumulado = 1200 }] };
        var n = NotasDeLosEstados.Armar(b, e, new FlujosDeEfectivoDto(), new CambiosEnElCapitalDto { Renglones = [new RenglonDeCapitalDto { Clave = "dividendos", Seccion = "propietarios", Nombre = "Dividendos decretados", Total = -3000 }] });

        n.AnteriorDelBalance.ShouldBe("31/12/2025");
        n.Notas[0].Parrafos.ShouldContain(p => p.Contains("fecha intermedia"));
        var inventarios = n.Notas.Single(x => x.Titulo == "Inventarios");
        inventarios.Tabla.Select(t => (t.Concepto, t.Actual, t.Anterior)).ShouldBe([("Inventario", 8000m, (decimal?)5000m), ("Total", 8000m, (decimal?)5000m)]);
        n.Notas.Single(x => x.Titulo == "Principales políticas contables").PorCompletar.ShouldContain(p => p.Contains("PEPS"));
        var capital = n.Notas.Single(x => x.Titulo == "Capital contable");
        capital.Parrafos.ShouldContain("Dividendos decretados: -$3,000.00.");
        capital.PorCompletar.ShouldContain(p => p.Contains("61.1"));
        n.Notas.Single(x => x.Titulo == "Impuestos a la utilidad").Parrafos.Single().ShouldContain("$1,200.00");
        n.Notas.Select(x => x.Numero).ShouldBe(Enumerable.Range(1, n.Notas.Count));
        n.PorRevisar.ShouldBe(["Revisa esto."]);
    }
}
