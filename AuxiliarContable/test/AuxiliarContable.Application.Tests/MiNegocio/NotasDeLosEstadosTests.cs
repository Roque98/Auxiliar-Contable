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
        n.Notas.Single(x => x.Titulo == "Principales políticas contables").PorCompletar.ShouldContain(p => p.Clave == "politica-C-4" && p.Pregunta.Contains("PEPS"));
        var capital = n.Notas.Single(x => x.Titulo == "Capital contable");
        capital.Parrafos.ShouldContain("Dividendos decretados: -$3,000.00.");
        capital.PorCompletar.ShouldContain(p => p.Pregunta.Contains("61.1") && p.PorEjercicio);
        n.Notas.Single(x => x.Titulo == "Impuestos a la utilidad").Parrafos.Single().ShouldContain("$1,200.00");
        n.Notas.Select(x => x.Numero).ShouldBe(Enumerable.Range(1, n.Notas.Count));
        n.PorRevisar.ShouldBe(["Revisa esto."]);
        var claves = n.Notas.SelectMany(x => x.PorCompletar).Select(p => p.Clave).ToList();
        claves.ShouldBeUnique();                                                        // con la clave se guarda el texto
        n.Faltan.ShouldBe(claves.Count);
    }

    [Fact]
    public void Lo_escrito_se_arrastra_salvo_lo_que_es_de_cada_ejercicio()
    {
        var b = new BalanceGeneralDto { Anio = 2026, Mes = 12, Secciones = [new SeccionDelBalanceDto { Clave = "capital" }] };
        NotasDto Armar(params NotasDeLosEstados.TextoGuardado[] t) =>
            NotasDeLosEstados.Armar(b, new EstadoDeResultadosDto { Anio = 2026, Mes = 12 }, new FlujosDeEfectivoDto(), new CambiosEnElCapitalDto(), t);
        PendienteDeNotaDto Punto(NotasDto n, string clave) => n.Notas.SelectMany(x => x.PorCompletar).Single(p => p.Clave == clave);

        var sinNada = Armar();
        var n = Armar(
            new("actividad", 2025, "Comercio al por menor de abarrotes."),               // de otro año: se arrastra
            new("autorizacion", 2025, "El 30 de marzo de 2026, por el administrador único."), // de cada ejercicio: no
            new("hechos-posteriores", 2026, "No hubo."),
            new("acciones", 2027, "Del año siguiente: no entra."));
        (Punto(n, "actividad").Texto, Punto(n, "actividad").DeAnio).ShouldBe(("Comercio al por menor de abarrotes.", (int?)2025));
        Punto(n, "autorizacion").Texto.ShouldBeNull();
        (Punto(n, "hechos-posteriores").Texto, Punto(n, "hechos-posteriores").DeAnio).ShouldBe(("No hubo.", (int?)null));
        Punto(n, "acciones").Texto.ShouldBeNull();
        n.Faltan.ShouldBe(sinNada.Faltan - 2);

        // Lo reescrito este año manda sobre lo arrastrado
        Punto(Armar(new("actividad", 2024, "Viejo."), new("actividad", 2026, "Nuevo.")), "actividad").ShouldSatisfyAllConditions(
            p => p.Texto.ShouldBe("Nuevo."), p => p.DeAnio.ShouldBeNull());
    }
}
