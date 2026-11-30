using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El paquete para entregar: los cuatro estados financieros básicos (NIF B-6, B-3, B-4 y B-2) con su comparativo y las
/// notas con lo que escribió el despacho, como texto con títulos y tablas que <see cref="Exportaciones.ArchivoDesdeTexto"/>
/// convierte en PDF o Word. Cada estado en hoja aparte; lo que siga «por completar» sale marcado para que no se entregue así.
/// Una no lucrativa (NIF B-16, párrafo 32.1) entrega situación financiera con su patrimonio por tipo, actividades y flujos.
/// </summary>
public static class PaqueteDeEstados
{
    public const int MaxCaracteres = 400_000;

    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    public const string MarcaPorCompletar = "POR COMPLETAR:";

    private static string P(decimal x) => NotasDeLosEstados.Pesos(x);

    private static string P(decimal? x) => x is { } v ? P(v) : "";

    /// <summary>Sin barras ni saltos: el texto va dentro de una celda o de un renglón.</summary>
    private static string L(string? s) => (s ?? "").Replace('|', '/').Replace('\r', ' ').Replace('\n', ' ').Trim();

    public static string Texto(string negocio, BalanceGeneralDto b, EstadoDeResultadosDto e, FlujosDeEfectivoDto f, CambiosEnElCapitalDto k, NotasDto n,
        EstadoDeActividadesDto? a = null)
    {
        var (anio, mes) = (b.Anio, b.Mes);
        var corte = $"{DateTime.DaysInMonth(anio, mes)} de {Meses[mes - 1]} de {anio}";
        var desde = f.Desde.Length == 7 && int.TryParse(f.Desde[5..], out var md) ? md : 1;
        var periodo = desde == 1 && mes == 12 ? $"el ejercicio {anio}" : $"el periodo de {Meses[desde - 1]} a {Meses[mes - 1]} de {anio}";
        var s = new StringBuilder();

        void Linea(string x = "") => s.Append(x).Append('\n');
        void Parrafo(string x)
        {
            Linea(L(x));
            Linea();
        }

        void Encabezado(string titulo)
        {
            Linea($"# {L(negocio)}");
            Linea($"## {titulo}");
            Parrafo("Cifras en pesos mexicanos.");
        }

        void Tabla(IReadOnlyList<string> columnas, IEnumerable<IReadOnlyList<string>> filas)
        {
            Linea("| " + string.Join(" | ", columnas.Select(L)) + " |");
            Linea("|" + string.Concat(columnas.Select(_ => " --- |")));
            foreach (var r in filas)
            {
                Linea("| " + string.Join(" | ", r.Select(L)) + " |");
            }

            Linea();
        }

        string[] Columnas(bool hay) => hay ? ["Concepto", "Actual", "Anterior"] : ["Concepto", "Actual"];
        string[] Fila(bool hay, string concepto, decimal actual, decimal? anterior) => hay ? [concepto, P(actual), P(anterior ?? 0)] : [concepto, P(actual)];

        // Portada e índice
        Linea($"# {L(negocio)}");
        Parrafo($"Estados financieros al {corte}");
        Parrafo("Contenido:");
        string[] contenido = a is null
            ? ["Estado de situación financiera", "Estado de resultado integral", "Estado de cambios en el capital contable", "Estado de flujos de efectivo", "Notas a los estados financieros"]
            : ["Estado de situación financiera", "Estado de actividades", "Estado de flujos de efectivo", "Notas a los estados financieros"];
        for (var i = 0; i < contenido.Length; i++)
        {
            Linea($"{i + 1}. {contenido[i]}");
        }

        Linea();
        if (b.HayAnterior || e.HayAnterior)
        {
            Parrafo("Cifras comparativas: " + string.Join("; ", new[]
            {
                b.HayAnterior ? $"el estado de situación financiera contra {b.Anterior}" : "",
                e.HayAnterior ? $"los del periodo contra {e.Anterior}" : "",
            }.Where(x => x.Length > 0)) + ".");
        }

        if (n.Faltan > 0)
        {
            Parrafo($"Borrador: faltan {n.Faltan} puntos por completar en las notas (marcados «{MarcaPorCompletar}»).");
        }

        // 1. Estado de situación financiera (NIF B-6)
        Linea("[[salto]]");
        Encabezado($"Estado de situación financiera al {corte}");
        if (b.HayAnterior)
        {
            Parrafo($"Comparado con {b.Anterior}.");
        }

        foreach (var sec in b.Secciones)
        {
            var filas = new List<IReadOnlyList<string>>();
            if (sec.Clave == "capital" && a is not null)
            {
                // El patrimonio por tipo de restricción (NIF B-16, párrafo 51.6), al cierre y al inicio del periodo
                Linea("### Patrimonio contable");
                var cols = new[] { "Concepto", "Al cierre", "Al inicio del periodo" };
                Tabla(cols, a.Secciones.Select(x => (IReadOnlyList<string>)[x.Nombre, P(x.PatrimonioAlFinal), P(x.PatrimonioAlInicio)])
                    .Append([$"Total del patrimonio contable", P(a.PatrimonioAlFinal), P(a.PatrimonioAlInicio)]));
                continue;
            }

            Linea($"### {L(sec.Nombre)}");
            if (sec.Clave == "capital")
            {
                filas.AddRange(sec.Rubros.Where(r => r.Saldo != 0 || (r.SaldoAnterior ?? 0) != 0).Select(r => Fila(b.HayAnterior, r.Nombre, r.Saldo, r.SaldoAnterior)));
            }
            else
            {
                foreach (var g in sec.Grupos)
                {
                    var rubros = g.Normas.SelectMany(x => x.Rubros).Where(r => r.Saldo != 0 || (r.SaldoAnterior ?? 0) != 0).ToList();
                    if (rubros.Count == 0)
                    {
                        continue;
                    }

                    filas.Add(Fila(b.HayAnterior, g.Nombre, g.Total, g.TotalAnterior));
                    filas.AddRange(rubros.Select(r => Fila(b.HayAnterior, "· " + r.Nombre, r.Saldo, r.SaldoAnterior)));
                }
            }

            filas.Add(Fila(b.HayAnterior, $"Total del {sec.Nombre.ToLowerInvariant()}", sec.Total, sec.TotalAnterior));
            Tabla(Columnas(b.HayAnterior), filas);
        }

        Tabla(Columnas(b.HayAnterior), [Fila(b.HayAnterior, a is null ? "Total del pasivo y del capital contable" : "Total del pasivo y del patrimonio contable", b.Pasivo + b.Capital,
            b.HayAnterior ? (b.PasivoAnterior ?? 0) + (b.CapitalAnterior ?? 0) : null)]);

        if (a is not null)
        {
            // 2. Estado de actividades (NIF B-16, párrafos 52.4 a 52.15): cada tipo de patrimonio con su cambio neto
            Linea("[[salto]]");
            Encabezado($"Estado de actividades por {periodo}");
            Parrafo(a.PorFuncion ? "Costos y gastos por función (NIF B-16, párrafo 52.17)." : "Costos y gastos por naturaleza (NIF B-16, párrafo 52.16).");
            if (a.HayAnterior)
            {
                Parrafo($"Comparado con {a.Anterior}.");
            }

            foreach (var x in a.Secciones)
            {
                Linea($"### {L(x.Nombre)}");
                Tabla(Columnas(a.HayAnterior), x.Renglones.Select(rr => Fila(a.HayAnterior, rr.Clase == "gasto" ? "Menos: " + rr.Nombre : rr.Nombre, rr.Importe, rr.ImporteAnterior))
                    .Append(Fila(a.HayAnterior, x.NombreDelCambio, x.CambioNeto, x.CambioNetoAnterior)));
            }

            Tabla(Columnas(a.HayAnterior),
            [
                Fila(a.HayAnterior, a.CambioNetoTotal < 0 ? "Disminución neta en el patrimonio contable" : "Incremento neto en el patrimonio contable", a.CambioNetoTotal, a.CambioNetoTotalAnterior),
                Fila(a.HayAnterior, "Patrimonio contable al inicio del periodo", a.PatrimonioAlInicio,
                    a.HayAnterior ? (a.PatrimonioAlFinalAnterior ?? 0) - (a.CambioNetoTotalAnterior ?? 0) : null),
                Fila(a.HayAnterior, "Patrimonio contable al final del periodo", a.PatrimonioAlFinal, a.PatrimonioAlFinalAnterior),
            ]);
        }
        else
        {
            // 2. Estado de resultado integral (NIF B-3)
            Linea("[[salto]]");
            Encabezado($"Estado de resultado integral por {periodo}");
            if (e.HayAnterior)
            {
                Parrafo($"Comparado con {e.Anterior}. Costos y gastos clasificados por función.");
            }

            Tabla(Columnas(e.HayAnterior), e.Renglones.Where(r => r.Nivel || r.Acumulado != 0 || (r.AcumuladoAnterior ?? 0) != 0)
                .Select(r => Fila(e.HayAnterior, (r.Resta ? "Menos: " : "") + r.Nombre, r.Acumulado, r.AcumuladoAnterior)));

            // 3. Estado de cambios en el capital contable (NIF B-4): solo los rubros que se movieron
            Linea("[[salto]]");
            Encabezado($"Estado de cambios en el capital contable por {periodo}");
            var usadas = Enumerable.Range(0, k.Columnas.Count).Where(i => k.Renglones.Any(r => i < r.Importes.Count && r.Importes[i] != 0)).ToList();
            if (usadas.Count == 0 && k.Columnas.Count > 0)
            {
                usadas.Add(0);
            }

            Tabla(["Concepto", .. usadas.Select(i => k.Columnas[i].Nombre), "Total"],
                k.Renglones.Where(r => r.Nivel || r.Total != 0 || r.Importes.Any(x => x != 0))
                    .Select(r => (IReadOnlyList<string>)new[] { r.Nombre }.Concat(usadas.Select(i => P(i < r.Importes.Count ? r.Importes[i] : 0))).Append(P(r.Total)).ToList()));
            if (k.HayAnterior)
            {
                Parrafo($"Capital contable al final de {k.Anterior}: {P(k.Renglones.FirstOrDefault(r => r.Clave == "final")?.TotalAnterior ?? 0)}.");
            }
        }

        // 4. Estado de flujos de efectivo (NIF B-2)
        Linea("[[salto]]");
        Encabezado($"Estado de flujos de efectivo por {periodo}");
        Parrafo("Método directo." + (f.HayAnterior ? $" Comparado con {f.Anterior}." : ""));
        var flujo = new List<IReadOnlyList<string>> { Fila(f.HayAnterior, "Efectivo al inicio del periodo", f.EfectivoAlInicio, f.EfectivoAlInicioAnterior) };
        foreach (var act in f.Actividades)
        {
            flujo.Add(Fila(f.HayAnterior, act.Nombre, act.Total, act.TotalAnterior));
            flujo.AddRange(act.Conceptos.Where(c => c.Importe != 0 || (c.ImporteAnterior ?? 0) != 0)
                .Select(c => Fila(f.HayAnterior, "· " + c.Nombre, c.Importe, c.ImporteAnterior)));
            if (act.Clave == "inversion")
            {
                flujo.Add(Fila(f.HayAnterior, "Efectivo excedente (a obtener) para aplicar en actividades de financiamiento", f.Excedente, f.ExcedenteAnterior));
            }
        }

        flujo.Add(Fila(f.HayAnterior, "Incremento (disminución) neto de efectivo", f.IncrementoNeto, f.IncrementoNetoAnterior));
        flujo.Add(Fila(f.HayAnterior, "Efectivo al final del periodo", f.EfectivoAlFinal, f.EfectivoAlFinalAnterior));
        Tabla(Columnas(f.HayAnterior), flujo);

        // 5. Notas
        Linea("[[salto]]");
        Encabezado($"Notas a los estados financieros al {corte}");
        foreach (var x in n.Notas)
        {
            Linea($"### {x.Numero}. {L(x.Titulo)}");
            if (x.Normas.Length > 0)
            {
                Parrafo($"(NIF {x.Normas})");
            }

            foreach (var p in x.Parrafos)
            {
                Parrafo(p);
            }

            if (x.Tabla.Count > 0)
            {
                var hay = x.Tabla.Any(t => t.Anterior is not null);
                Tabla(Columnas(hay), x.Tabla.Select(t => Fila(hay, t.Concepto, t.Actual, t.Anterior)));
            }

            foreach (var p in x.PorCompletar.Where(p => p.Texto is not null))
            {
                Parrafo(p.Texto!);
            }

            var faltan = x.PorCompletar.Where(p => p.Texto is null).ToList();
            foreach (var p in faltan)
            {
                Linea($"- {MarcaPorCompletar} {L(p.Pregunta)}");
            }

            if (faltan.Count > 0)
            {
                Linea();
            }
        }

        Parrafo($"Las notas adjuntas son parte integrante de estos estados financieros.");
        Linea("[[firma: Representante legal]]");
        Linea("[[firma: Elaboró]]");
        return s.ToString();
    }
}
