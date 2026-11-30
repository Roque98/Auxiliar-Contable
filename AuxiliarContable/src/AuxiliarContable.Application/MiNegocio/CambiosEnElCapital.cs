using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de cambios en el capital contable (NIF B-4) de las pólizas, sin IA. Concilia los saldos iniciales y finales
/// de cada rubro del capital (51.4): capital social, aportaciones para futuros aumentos, prima, reservas, resultados
/// acumulados y otros resultados integrales. Cada póliza que toca capital (cuentas 3) cae en un renglón según su
/// contrapartida (52.1.1): con efectivo o con otras cuentas de balance son movimientos de propietarios (aportaciones,
/// reembolsos, dividendos) o ajustes de años anteriores; solo entre cuentas de capital, reservas o capitalizaciones; contra
/// ingresos y gastos, la póliza de cierre. Los ingresos, costos y gastos del periodo son la utilidad neta, que con los ORI
/// forman el resultado integral (52.7.1). Los saldos finales son la suma algebraica (52.8.1) y dan el capital del balance.
/// </summary>
public static class CambiosEnElCapital
{
    // Columnas: los rubros del capital (51.4)
    public const string CapitalSocial = "capital_social";
    public const string Aportaciones = "aportaciones";
    public const string Prima = "prima";
    public const string Reservas = "reservas";
    public const string Resultados = "resultados";
    public const string Ori = "ori";

    public sealed record Columna(string Clave, string Nombre, string Grupo, string Explicacion);

    public static readonly IReadOnlyList<Columna> Columnas =
    [
        new(CapitalSocial, "Capital social", "Capital contribuido", "Lo que los dueños aportaron y quedó en el capital social (fijo y variable)."),
        new(Aportaciones, "Aportaciones para futuros aumentos de capital", "Capital contribuido", "Lo aportado que la asamblea acordó capitalizar después (NIF C-11, párrafo 42.4.1)."),
        new(Prima, "Prima en emisión de acciones", "Capital contribuido", "Lo que pagaron los dueños por encima del valor de sus acciones o partes sociales."),
        new(Reservas, "Reservas de capital", "Capital ganado", "Utilidades separadas por ley o por los dueños para un fin, como la reserva legal."),
        new(Resultados, "Resultados acumulados", "Capital ganado", "Las utilidades o pérdidas de este y de años anteriores que no se han repartido."),
        new(Ori, "Otros resultados integrales", "Capital ganado", "Resultados ya devengados que esperan su realización, como la valuación de coberturas."),
    ];

    // Renglones (52.1.1), en su orden
    public const string Inicial = "inicial";
    public const string Ajustes = "ajustes";
    public const string AportacionesDeCapital = "aportaciones";
    public const string Reembolsos = "reembolsos";
    public const string Dividendos = "dividendos";
    public const string Capitalizaciones = "capitalizaciones";
    public const string MovimientosDeReservas = "reservas";
    public const string Traspasos = "traspasos";
    public const string Utilidad = "utilidad";
    public const string OtrosResultados = "ori";

    public static readonly IReadOnlySet<string> DePropietarios = new HashSet<string> { AportacionesDeCapital, Reembolsos, Dividendos, Capitalizaciones };
    public static readonly IReadOnlySet<string> DelResultadoIntegral = new HashSet<string> { Utilidad, OtrosResultados };

    private static bool Empieza(string cuenta, string prefijo) =>
        cuenta == prefijo || cuenta.StartsWith(prefijo + ".", StringComparison.Ordinal);

    /// <summary>La columna de una cuenta de capital (3) o de resultados (4 a 7, que son resultados acumulados).</summary>
    public static string ColumnaDe(string cuenta)
    {
        if (Empieza(cuenta, "301.03"))
        {
            return Aportaciones;
        }

        if (Empieza(cuenta, "301.04") || Empieza(cuenta, "301.05"))
        {
            return Prima;
        }

        if (Empieza(cuenta, "301") || Empieza(cuenta, "302.01") || Empieza(cuenta, "302.02"))
        {
            return CapitalSocial;                                  // el patrimonio (302) de una no lucrativa, en su lugar
        }

        if (Empieza(cuenta, "303"))
        {
            return Reservas;
        }

        return Empieza(cuenta, "304.03") || Empieza(cuenta, "305.03") ? Ori : Resultados;
    }

    public static bool EsDeCapital(string cuenta) => cuenta.Length > 0 && cuenta[0] == '3';

    private static bool EsDeResultados(string cuenta) => cuenta.Length > 0 && cuenta[0] is '4' or '5' or '6' or '7';

    private static bool Contribuido(string columna) => columna is CapitalSocial or Aportaciones or Prima;

    public sealed record Movimiento(string Renglon, string Columna, decimal Importe, AnalisisDeProveedores.PolizaDelLibro? Poliza);

    public sealed class Resultado
    {
        public Dictionary<string, decimal> Inicial { get; } = Columnas.ToDictionary(c => c.Clave, _ => 0m);
        public List<Movimiento> Movimientos { get; } = [];

        /// <summary>Si alguna póliza de cierre traspasó los ingresos y gastos al capital.</summary>
        public bool HuboCierre { get; set; }

        public decimal Total(string renglon, string columna) =>
            Math.Round(Movimientos.Where(m => m.Renglon == renglon && m.Columna == columna).Sum(m => m.Importe), 2);

        public decimal Total(string renglon) => Math.Round(Movimientos.Where(m => m.Renglon == renglon).Sum(m => m.Importe), 2);

        public decimal Final(string columna) => Math.Round(Inicial[columna] + Movimientos.Where(m => m.Columna == columna).Sum(m => m.Importe), 2);

        public decimal CapitalAlInicio => Math.Round(Inicial.Values.Sum(), 2);
        public decimal CapitalAlFinal => Math.Round(Columnas.Sum(c => Final(c.Clave)), 2);
    }

    /// <summary>
    /// <paramref name="saldosIniciales"/>: lo que había al empezar el periodo, por cuenta, en efecto acreedor (haber − debe):
    /// la apertura y lo de antes de <paramref name="desde"/>. <paramref name="utilidadDeApertura"/>: los ingresos y gastos de
    /// una apertura a mitad del año, que son del ejercicio. Las pólizas fuera de [desde, hasta] no entran.
    /// </summary>
    public static Resultado Calcular(IEnumerable<(string Cuenta, decimal Efecto)> saldosIniciales, decimal utilidadDeApertura,
        IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, int desde, int hasta)
    {
        var r = new Resultado();
        foreach (var (cuenta, efecto) in saldosIniciales.Where(s => EsDeCapital(s.Cuenta) || EsDeResultados(s.Cuenta)))
        {
            r.Inicial[ColumnaDe(cuenta)] += efecto;
        }

        foreach (var c in Columnas)
        {
            r.Inicial[c.Clave] = Math.Round(r.Inicial[c.Clave], 2);
        }

        if (utilidadDeApertura != 0)
        {
            r.Movimientos.Add(new Movimiento(Utilidad, Resultados, utilidadDeApertura, null));
        }

        foreach (var p in polizas.Where(p => p.Clave >= desde && p.Clave <= hasta))
        {
            var movs = p.Poliza.Movimientos;
            var deResultados = Math.Round(movs.Where(m => EsDeResultados(m.Cuenta)).Sum(m => m.Haber - m.Debe), 2);
            if (deResultados != 0)
            {
                r.Movimientos.Add(new Movimiento(Utilidad, Resultados, deResultados, p));
            }

            var capital = movs.Where(m => EsDeCapital(m.Cuenta)).GroupBy(m => ColumnaDe(m.Cuenta))
                .Select(g => (Columna: g.Key, Importe: Math.Round(g.Sum(m => m.Haber - m.Debe), 2))).Where(x => x.Importe != 0).ToList();
            if (capital.Count == 0)
            {
                continue;
            }

            var otras = movs.Where(m => !EsDeCapital(m.Cuenta) && !EsDeResultados(m.Cuenta) && (m.Debe != 0 || m.Haber != 0)).ToList();
            var conResultados = movs.Any(m => EsDeResultados(m.Cuenta));
            var tocaReservas = capital.Any(x => x.Columna == Reservas);
            var tocaContribuido = capital.Any(x => Contribuido(x.Columna));
            // Dividendo: sale de resultados contra dividendos por pagar (214) o contra caja y bancos
            var aLosDuenos = otras.Any(m => Empieza(m.Cuenta, "214") || FlujosDeEfectivo.EsEfectivo(m.Cuenta));
            foreach (var (columna, importe) in capital)
            {
                string renglon;
                if (otras.Count == 0)
                {
                    if (conResultados)
                    {
                        renglon = columna == Ori ? OtrosResultados : Utilidad;           // póliza de cierre
                        r.HuboCierre = true;
                    }
                    else
                    {
                        renglon = tocaReservas ? MovimientosDeReservas : tocaContribuido ? Capitalizaciones : Traspasos;
                    }
                }
                else if (Contribuido(columna))
                {
                    renglon = importe > 0 ? AportacionesDeCapital : Reembolsos;
                }
                else
                {
                    renglon = columna switch
                    {
                        Reservas => MovimientosDeReservas,
                        Ori => OtrosResultados,
                        _ => importe < 0 && aLosDuenos ? Dividendos : Ajustes,
                    };
                }

                r.Movimientos.Add(new Movimiento(renglon, columna, importe, p));
            }
        }

        return r;
    }
}
