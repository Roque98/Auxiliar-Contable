using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Las notas a los estados financieros, sin IA, con lo que ya dicen los cuatro estados: bases de preparación, políticas
/// contables (el resumen propio de cómo valúa cada NIF que aparece), la integración de cada rubro del balance con su
/// comparativo, el capital, el resultado, los impuestos a la utilidad, el flujo y los hechos posteriores. Lo que la
/// contabilidad no sabe (la actividad, quién autorizó la emisión, la fórmula de costo de inventarios…) queda «por
/// completar», con la norma que lo pide, y con su clave estable para guardar lo que escriba el despacho; las revelaciones
/// de cada NIF salen de su ficha. Lo escrito en un ejercicio se arrastra a los siguientes, salvo lo que es de cada ejercicio
/// (la fecha de autorización, los dividendos por clase, la tasa efectiva, los hechos posteriores).
/// </summary>
public static class NotasDeLosEstados
{
    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    public static string Pesos(decimal x) => (x < 0 ? "-$" : "$") + Math.Abs(x).ToString("#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>Lo que el despacho escribió en un punto «por completar», del ejercicio en que lo escribió.</summary>
    public sealed record TextoGuardado(string Clave, int Anio, string Texto);

    /// <summary>Un punto por completar: su clave estable, la pregunta y si es de cada ejercicio (no se arrastra).</summary>
    private sealed record Falta(string Clave, string Pregunta, bool PorEjercicio = false);

    public static NotasDto Armar(BalanceGeneralDto b, EstadoDeResultadosDto e, FlujosDeEfectivoDto f, CambiosEnElCapitalDto k,
        IEnumerable<TextoGuardado>? textos = null, EstadoDeActividadesDto? actividades = null)
    {
        // Una no lucrativa (NIF B-16) presenta el estado de actividades en lugar del de resultado integral y del de cambios en el capital
        var noLucrativa = actividades is not null;
        var (anio, mes) = (b.Anio, b.Mes);
        var dto = new NotasDto
        {
            Anio = anio, Mes = mes, HayContabilidad = b.HayContabilidad,
            AnteriorDelBalance = b.HayAnterior ? b.Anterior : "", AnteriorDelPeriodo = e.HayAnterior ? e.Anterior : "",
        };
        var corte = $"{DateTime.DaysInMonth(anio, mes)} de {Meses[mes - 1]} de {anio}";
        var periodo = mes == 12 ? $"el ejercicio {anio}" : $"el periodo de enero a {Meses[mes - 1]} de {anio}";
        decimal? Ant(bool hay, decimal? x) => hay ? x ?? 0 : null;
        FichaNifDto? Ficha(string clave) => NormasDelBalance.Ficha(clave);
        IEnumerable<Falta> Revela(string clave) =>
            Ficha(clave) is { Revela.Length: > 0 } fi ? [new Falta($"revela-{clave}", $"Lo que pide revelar la NIF {clave}: {fi.Revela}")] : [];

        // De cada clave, lo del ejercicio o, si se arrastra, lo del ejercicio anterior más reciente
        var guardados = (textos ?? []).Where(t => t.Anio <= anio && !string.IsNullOrWhiteSpace(t.Texto)).GroupBy(t => t.Clave)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.Anio).ToList());
        PendienteDeNotaDto Pendiente(Falta x)
        {
            var t = guardados.TryGetValue(x.Clave, out var l) ? l.FirstOrDefault(t => !x.PorEjercicio || t.Anio == anio) : null;
            return new PendienteDeNotaDto
            {
                Clave = x.Clave, Pregunta = x.Pregunta, PorEjercicio = x.PorEjercicio, Texto = t?.Texto, DeAnio = t is { } y && y.Anio != anio ? y.Anio : null,
            };
        }

        void Nota(string titulo, string normas, IEnumerable<string> parrafos, IEnumerable<RenglonDeNotaDto>? tabla = null, IEnumerable<Falta>? porCompletar = null) =>
            dto.Notas.Add(new NotaDto
            {
                Numero = dto.Notas.Count + 1, Titulo = titulo, Normas = normas, Parrafos = parrafos.ToList(),
                Tabla = (tabla ?? []).ToList(), PorCompletar = (porCompletar ?? []).Select(Pendiente).ToList(),
            });

        // 1. Bases de preparación
        var bases = new List<string>
        {
            $"Los estados financieros se prepararon conforme a las Normas de Información Financiera (NIF) mexicanas emitidas por el CINIF y vigentes en {anio}.",
            $"Comprenden el estado de situación financiera al {corte}, y {(noLucrativa ? "el estado de actividades" : "el estado de resultado integral, el de cambios en el capital contable")} y el de flujos de efectivo por {periodo}"
            + (b.HayAnterior || e.HayAnterior ? $"; se comparan con {(b.HayAnterior ? b.Anterior : "")}{(b.HayAnterior && e.HayAnterior ? " y con " : "")}{(e.HayAnterior ? e.Anterior : "")}." : "."),
        };
        if (mes != 12)
        {
            bases.Add("Son estados financieros a una fecha intermedia: no abarcan el ejercicio completo (NIF B-9).");
        }

        bases.Add("Las cifras están en pesos mexicanos, a valores nominales, porque el entorno económico se considera no inflacionario: la inflación acumulada de los tres años anteriores es menor al 26 % (NIF B-10, párrafo 30.3).");
        if (!b.HayAnterior && !e.HayAnterior)
        {
            bases.Add("No se presentan cifras comparativas porque no hay contabilidad del periodo anterior en la plataforma; la NIF pide comparar por lo menos con el periodo anterior (NIF B-4, párrafo 53.2).");
        }

        if (noLucrativa)
        {
            bases.Add("Es una entidad con propósitos no lucrativos: presenta sus estados conforme a la NIF B-16 y reconoce los donativos conforme a la NIF E-2.");
        }

        Nota("Actividad de la entidad y bases de preparación", noLucrativa ? "A-1, B-9, B-10, B-13, B-16" : "A-1, B-9, B-10, B-13", bases, porCompletar:
        [
            new("actividad", "La actividad principal de la entidad, su forma jurídica y desde cuándo opera."),
            new("autorizacion", "La fecha en que se autorizó la emisión de los estados financieros y el nombre de quien o del órgano que la autorizó (NIF B-13, párrafo 64.1).", PorEjercicio: true),
            new("moneda", "Confirma que la moneda funcional es el peso mexicano."),
        ]);

        // 2. Políticas contables: cómo valúa cada NIF que aparece en los estados
        var normasDelBalance = b.Secciones.SelectMany(s => s.Grupos).SelectMany(g => g.Normas)
            .Where(n => n.Clave != "otras" && (n.Saldo != 0 || (n.SaldoAnterior ?? 0) != 0)).Select(n => n.Clave);
        var normasDelResultado = e.Renglones.SelectMany(r => r.Normas).Where(n => n.Clave != "otras" && n.Saldo != 0).Select(n => n.Clave);
        var usadas = normasDelBalance.Concat(normasDelResultado).SelectMany(c => c.Split(',', StringSplitOptions.TrimEntries)).Distinct().ToList();
        var politicas = usadas.Select(Ficha).Where(fi => fi is { Valua.Length: > 0 })
            .Select(fi => $"{fi!.Nombre} (NIF {fi.Clave}): {fi.Valua}").ToList();
        var faltan = new List<Falta>();
        if (usadas.Contains("C-4"))
        {
            faltan.Add(new("politica-C-4", "La fórmula con que se asigna el costo de los inventarios: costos identificados, costos promedios o PEPS (NIF C-4, párrafo 46.1.1.1)."));
        }

        if (usadas.Contains("C-6"))
        {
            faltan.Add(new("politica-C-6", "El método y las tasas de depreciación de cada clase de propiedades, planta y equipo (NIF C-6)."));
        }

        if (usadas.Contains("D-1"))
        {
            faltan.Add(new("politica-D-1", "Cuándo se reconocen los ingresos: al transferir el control del bien o al prestar el servicio (NIF D-1)."));
        }

        Nota("Principales políticas contables", string.Join(", ", usadas),
            politicas.Count > 0 ? politicas : ["Todavía no hay saldos: las políticas se describen conforme aparezcan los rubros."], porCompletar: faltan);

        // 3. Una nota por cada NIF del activo y del pasivo, con su integración y comparativo
        foreach (var s in b.Secciones.Where(s => s.Clave != "capital"))
        {
            foreach (var g in s.Grupos.SelectMany(g => g.Normas.Select(n => (Grupo: g, Norma: n))).GroupBy(x => x.Norma.Clave))
            {
                var varios = g.Select(x => x.Grupo.Nombre).Distinct().Count() > 1;
                var filas = g.SelectMany(x => x.Norma.Rubros.Where(r => r.Saldo != 0 || (r.SaldoAnterior ?? 0) != 0).Select(r => new RenglonDeNotaDto
                {
                    Concepto = r.Nombre + (varios ? $" ({x.Grupo.Nombre.ToLowerInvariant()})" : ""), Actual = r.Saldo, Anterior = Ant(b.HayAnterior, r.SaldoAnterior),
                })).ToList();
                if (filas.Count == 0)
                {
                    continue;
                }

                filas.Add(new RenglonDeNotaDto
                {
                    Concepto = "Total", Total = true, Actual = Math.Round(filas.Sum(x => x.Actual), 2),
                    Anterior = b.HayAnterior ? Math.Round(filas.Sum(x => x.Anterior ?? 0), 2) : null,
                });
                var primera = g.First().Norma;
                Nota(primera.Nombre, g.Key == "otras" ? "" : string.Join(", ", primera.TambienAplica.Prepend(g.Key)),
                    [$"Integración al {corte}{(b.HayAnterior ? $", comparada con {b.Anterior}" : "")}."], filas,
                    g.Key == "otras" ? [new Falta("otras-cuentas", "Estas cuentas no tienen NIF en el código agrupador: explica qué son.")] : Revela(g.Key));
            }
        }

        // 4. Capital contable (o patrimonio, en una no lucrativa)
        var capital = b.Secciones.FirstOrDefault(s => s.Clave == "capital");
        if (actividades is not null)
        {
            var filasDePatrimonio = actividades.Secciones.Select(x => new RenglonDeNotaDto { Concepto = x.Nombre, Actual = x.PatrimonioAlFinal, Anterior = x.PatrimonioAlInicio }).ToList();
            filasDePatrimonio.Add(new RenglonDeNotaDto { Concepto = "Total del patrimonio contable", Total = true, Actual = actividades.PatrimonioAlFinal, Anterior = actividades.PatrimonioAlInicio });
            var faltaDePatrimonio = new List<Falta>
            {
                new("restricciones", "La naturaleza y el monto de las restricciones temporales y permanentes de los donantes, su plazo, y las asignaciones que se haya impuesto la administración (NIF B-16)."),
                new("politica-donativos", "Si los donativos cuya restricción se cumple en el mismo periodo se presentan directo en el patrimonio no restringido, y que esa política se sigue siempre (NIF B-16, párrafo 52.10)."),
            };
            faltaDePatrimonio.AddRange(Revela("B-16"));
            faltaDePatrimonio.AddRange(Revela("E-2"));
            Nota("Patrimonio contable", "B-16, E-2",
            [
                $"El patrimonio se clasifica según las restricciones de los donantes (NIF B-16, párrafo 51.6). La tabla compara el saldo al {corte} con el del inicio del periodo.",
                $"En {periodo} el patrimonio tuvo {(actividades.CambioNetoTotal < 0 ? "una disminución neta" : "un incremento neto")} de {Pesos(Math.Abs(actividades.CambioNetoTotal))} (el detalle está en el estado de actividades).",
            ], filasDePatrimonio, faltaDePatrimonio);
        }
        else
        {
            var filasDeCapital = (capital?.Rubros ?? []).Where(r => r.Saldo != 0 || (r.SaldoAnterior ?? 0) != 0)
                .Select(r => new RenglonDeNotaDto { Concepto = r.Nombre, Actual = r.Saldo, Anterior = Ant(b.HayAnterior, r.SaldoAnterior) }).ToList();
            filasDeCapital.Add(new RenglonDeNotaDto { Concepto = "Total del capital contable", Total = true, Actual = b.Capital, Anterior = b.HayAnterior ? b.CapitalAnterior ?? 0 : null });
            var deLosDuenos = k.Renglones.Where(r => r.Seccion == "propietarios" && r.Total != 0 || r.Clave == "reservas" && r.Total != 0)
                .Select(r => $"{r.Nombre}: {Pesos(r.Total)}.").ToList();
            var parrafosDeCapital = new List<string>
            {
                deLosDuenos.Count == 0
                    ? $"En {periodo} no hubo aportaciones, reembolsos, dividendos ni movimientos de reservas."
                    : $"Movimientos de {periodo} (el detalle está en el estado de cambios en el capital contable):",
            };
            parrafosDeCapital.AddRange(deLosDuenos);
            var faltaDeCapital = new List<Falta> { new("acciones", "El número, la clase y el valor de las acciones o partes sociales, y cuánto es capital fijo y cuánto variable.") };
            if (k.Renglones.Any(r => r.Clave == "dividendos" && r.Total != 0))
            {
                faltaDeCapital.Add(new("dividendos-por-clase", "El importe de los dividendos distribuidos por cada clase de acciones (NIF B-4, párrafo 61.1).", PorEjercicio: true));
            }

            faltaDeCapital.AddRange(Revela("C-11"));
            Nota("Capital contable", "C-11, B-4", parrafosDeCapital, filasDeCapital, faltaDeCapital);
        }

        // 5. El resultado del periodo
        if (actividades is not null)
        {
            Nota("Ingresos, costos y gastos", "B-16, E-2, D-1",
                [$"Por {periodo}{(actividades.HayAnterior ? $", comparado con {actividades.Anterior}" : "")}, por tipo de patrimonio; los costos y gastos {(actividades.PorFuncion ? "por función: servicios por programas y actividades de apoyo (NIF B-16, párrafo 52.17)" : "por naturaleza (NIF B-16, párrafo 52.16)")}."],
                actividades.Secciones.SelectMany(x => x.Renglones.Select(rr => new RenglonDeNotaDto
                {
                    Concepto = rr.Nombre + (x.Clave == EstadoDeActividades.NoRestringido ? "" : $" ({x.Nombre.ToLowerInvariant()})"), Actual = rr.Importe,
                    Anterior = Ant(actividades.HayAnterior, rr.ImporteAnterior),
                })).Append(new RenglonDeNotaDto
                {
                    Concepto = "Cambio neto en el patrimonio contable", Actual = actividades.CambioNetoTotal, Total = true,
                    Anterior = Ant(actividades.HayAnterior, actividades.CambioNetoTotalAnterior),
                }),
                actividades.PorFuncion
                    ? [new Falta("naturaleza-gastos", "Como los gastos van por función, desglosa en esta nota su naturaleza: sueldos, renta, depreciación, etc. (NIF B-16).")]
                    : null);
        }
        else
        {
            Nota("Ingresos, costos y gastos", "B-3, D-1",
                [$"Por {periodo}, con los costos y gastos clasificados por función (NIF B-3){(e.HayAnterior ? $"; se comparan con {e.Anterior}" : "")}."],
                e.Renglones.Select(r => new RenglonDeNotaDto
                {
                    Concepto = (r.Resta ? "Menos: " : "") + r.Nombre, Actual = r.Acumulado, Anterior = Ant(e.HayAnterior, r.AcumuladoAnterior), Total = r.Nivel,
                }), Revela("B-3"));
        }

        // 6. Impuestos a la utilidad
        var isr = e.Renglones.FirstOrDefault(r => r.Clave == "impuestos");
        Nota("Impuestos a la utilidad", "D-4",
            [isr is { Acumulado: not 0m } ? $"En {periodo} se registraron impuestos a la utilidad por {Pesos(isr.Acumulado)}." : $"En {periodo} no hay impuestos a la utilidad registrados."],
            isr == null ? null : [new RenglonDeNotaDto { Concepto = isr.Nombre, Actual = isr.Acumulado, Anterior = Ant(e.HayAnterior, isr.AcumuladoAnterior) }],
            Revela("D-4").Prepend(new Falta("tasa-efectiva", "La conciliación entre la tasa legal del ISR y la tasa efectiva, y los impuestos diferidos, si los hay (NIF D-4).", PorEjercicio: true)));

        // 7. Flujo de efectivo
        var sinEfectivo = f.Indirecto.FirstOrDefault(r => r.Nombre.StartsWith("Operaciones sin efectivo", StringComparison.Ordinal))?.Importe ?? 0;
        var filasDeFlujo = f.Actividades.Select(a => new RenglonDeNotaDto { Concepto = a.Nombre, Actual = a.Total, Anterior = Ant(f.HayAnterior, a.TotalAnterior) }).ToList();
        filasDeFlujo.Add(new RenglonDeNotaDto { Concepto = "Incremento (disminución) neto de efectivo", Actual = f.IncrementoNeto, Anterior = Ant(f.HayAnterior, f.IncrementoNetoAnterior), Total = true });
        filasDeFlujo.Add(new RenglonDeNotaDto { Concepto = "Efectivo al final del periodo", Actual = f.EfectivoAlFinal, Anterior = Ant(f.HayAnterior, f.EfectivoAlFinalAnterior), Total = true });
        Nota("Estado de flujos de efectivo", "B-2",
        [
            "Se preparó por el método directo con los registros contables; el efectivo son caja y bancos (NIF C-1).",
            sinEfectivo != 0
                ? $"Hubo operaciones de inversión y financiamiento que no requirieron efectivo por {Pesos(Math.Abs(sinEfectivo))} (por ejemplo, activo comprado a crédito); no forman parte del estado (NIF B-2, párrafo 62.1)."
                : "No hubo operaciones de inversión o financiamiento sin efectivo registradas.",
        ], filasDeFlujo, Revela("B-2"));

        // 8. Hechos posteriores
        Nota("Hechos posteriores", "B-13", [$"Lo ocurrido después del {corte} y antes de emitir los estados."], porCompletar:
        [
            new("hechos-posteriores", "Si hubo hechos que dan evidencia de condiciones que ya existían al cierre, se ajustan los estados; si no, no se reconocen (NIF B-13, párrafo 32.2). Describe los importantes o escribe que no hubo.", PorEjercicio: true),
        ]);

        dto.Faltan = dto.Notas.Sum(x => x.PorCompletar.Count(p => p.Texto is null));
        dto.PorRevisar = b.Avisos.Concat(e.Avisos).Concat(f.Avisos).Concat(k.Avisos).Distinct().ToList();
        return dto;
    }
}
