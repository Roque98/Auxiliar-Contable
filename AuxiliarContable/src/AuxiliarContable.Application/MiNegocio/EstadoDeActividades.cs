using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de actividades de una entidad con propósitos no lucrativos (NIF B-16, párrafos 52.4 a 52.20), de las pólizas y
/// sin IA. Cada ingreso, costo y gasto cae en el patrimonio de su cuenta: no restringido, salvo las cuentas que el despacho
/// declaró restringidas temporal o permanentemente (lo que no se identifica con un tipo va al no restringido, 52.8). Las
/// pólizas solo entre cuentas de patrimonio de distinto tipo son reclasificaciones, como la liberación de restricciones
/// (52.9); las de patrimonio contra otras cuentas de balance, aportaciones de los patrocinadores (NIF A-1, 52.8.1). La póliza
/// de cierre no cambia el patrimonio y no entra. Los gastos van por función (servicios por programa y actividades de
/// apoyo, 52.17) si el despacho dijo cuáles son de programas; si no, por naturaleza (52.16 b).
/// </summary>
public static class EstadoDeActividades
{
    public const string NoRestringido = "no_restringido";
    public const string Temporal = "temporal";
    public const string Permanente = "permanente";

    public static readonly IReadOnlyList<(string Clave, string Nombre, string Explicacion)> Tipos =
    [
        (NoRestringido, "Patrimonio no restringido", "Lo que la entidad puede usar sin limitaciones de los donantes (NIF B-16, párrafo 51.6 a)."),
        (Temporal, "Patrimonio restringido temporalmente", "Donativos cuyo uso limitó el donante por un plazo o un propósito; al cumplirse se liberan al no restringido (51.6 b)."),
        (Permanente, "Patrimonio restringido permanentemente", "Donativos que el donante limitó para siempre, como un fondo cuyo capital no se puede gastar (51.6 c)."),
    ];

    // Renglones
    public const string Donativos = "donativos";
    public const string Aportaciones = "aportaciones";
    public const string Reclasificaciones = "reclasificaciones";
    public const string Programas = "programas";
    public const string Apoyo = "apoyo";
    public const string OtrosDelPatrimonio = "otros_patrimonio";

    public sealed record Restricciones(IReadOnlyList<string> Temporales, IReadOnlyList<string> Permanentes, IReadOnlyList<string> DeProgramas)
    {
        public static readonly Restricciones Ninguna = new([], [], []);
    }

    private static bool Empieza(string cuenta, string prefijo) =>
        cuenta == prefijo || cuenta.StartsWith(prefijo + ".", StringComparison.Ordinal);

    public static string TipoDe(string cuenta, Restricciones r) =>
        r.Permanentes.Any(p => Empieza(cuenta, p)) ? Permanente : r.Temporales.Any(p => Empieza(cuenta, p)) ? Temporal : NoRestringido;

    private static bool DePatrimonio(string cuenta) => cuenta.Length > 0 && cuenta[0] == '3';

    private static bool DeResultados(string cuenta) => cuenta.Length > 0 && cuenta[0] is '4' or '5' or '6' or '7';

    /// <summary>Importe: positivo aumenta el patrimonio (ingresos, aportaciones), negativo lo disminuye (costos y gastos).</summary>
    public sealed record Movimiento(string Tipo, string Renglon, string Nombre, string Clase, decimal Importe, AnalisisDeProveedores.PolizaDelLibro? Poliza);

    public sealed class Resultado
    {
        public Dictionary<string, decimal> Inicial { get; } = Tipos.ToDictionary(t => t.Clave, _ => 0m);
        public List<Movimiento> Movimientos { get; } = [];
        public bool HuboCierre { get; set; }
        public bool PorFuncion { get; set; }

        public decimal CambioNeto(string tipo) => Math.Round(Movimientos.Where(m => m.Tipo == tipo).Sum(m => m.Importe), 2);
        public decimal Final(string tipo) => Math.Round(Inicial[tipo] + CambioNeto(tipo), 2);
        public decimal CambioNetoTotal => Math.Round(Movimientos.Sum(m => m.Importe), 2);
        public decimal AlInicio => Math.Round(Inicial.Values.Sum(), 2);
        public decimal AlFinal => Math.Round(AlInicio + CambioNetoTotal, 2);
    }

    /// <param name="saldosIniciales">Lo que había al empezar, por cuenta, en efecto acreedor (haber − debe).</param>
    /// <param name="resultadosDeApertura">Ingresos y gastos de una apertura a mitad del año: son del periodo.</param>
    /// <param name="nombre">El nombre del rubro (tres dígitos) en el código agrupador.</param>
    /// <param name="esIngreso">Si una cuenta 4 a 7 es de naturaleza acreedora (ingreso) o deudora (costo o gasto).</param>
    public static Resultado Calcular(IEnumerable<(string Cuenta, decimal Efecto)> saldosIniciales, IEnumerable<(string Cuenta, decimal Efecto)> resultadosDeApertura,
        IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, int desde, int hasta, Restricciones restricciones, Func<string, string> nombre,
        Func<string, bool> esIngreso)
    {
        var r = new Resultado { PorFuncion = restricciones.DeProgramas.Count > 0 };
        foreach (var (cuenta, efecto) in saldosIniciales.Where(s => DePatrimonio(s.Cuenta) || DeResultados(s.Cuenta)))
        {
            r.Inicial[TipoDe(cuenta, restricciones)] += efecto;
        }

        foreach (var t in Tipos)
        {
            r.Inicial[t.Clave] = Math.Round(r.Inicial[t.Clave], 2);
        }

        void DeResultado(string cuenta, decimal efecto, AnalisisDeProveedores.PolizaDelLibro? p)
        {
            if (efecto == 0)
            {
                return;
            }

            var tipo = TipoDe(cuenta, restricciones);
            var rubro = Concentrado.HojaContable.Rubro(cuenta);
            if (esIngreso(cuenta))
            {
                var donativo = Empieza(cuenta, "401.31");
                r.Movimientos.Add(new Movimiento(tipo, donativo ? Donativos : "i" + rubro, donativo ? "Donativos recibidos" : nombre(rubro), "ingreso", efecto, p));
            }
            else if (r.PorFuncion)
            {
                var programa = restricciones.DeProgramas.Any(x => Empieza(cuenta, x));
                r.Movimientos.Add(new Movimiento(tipo, programa ? Programas : Apoyo,
                    programa ? "Servicios por programas o actividades" : "Actividades de apoyo (administración, recaudación de fondos y generales)", "gasto", efecto, p));
            }
            else
            {
                r.Movimientos.Add(new Movimiento(tipo, "g" + rubro, nombre(rubro), "gasto", efecto, p));
            }
        }

        foreach (var (cuenta, efecto) in resultadosDeApertura.Where(s => DeResultados(s.Cuenta)))
        {
            DeResultado(cuenta, Math.Round(efecto, 2), null);
        }

        foreach (var p in polizas.Where(p => p.Clave >= desde && p.Clave <= hasta))
        {
            var movs = p.Poliza.Movimientos.Where(m => m.Debe != 0 || m.Haber != 0).ToList();
            var patrimonio = movs.Where(m => DePatrimonio(m.Cuenta)).ToList();
            var resultados = movs.Where(m => DeResultados(m.Cuenta)).ToList();
            var otras = movs.Count - patrimonio.Count - resultados.Count;
            if (patrimonio.Count > 0 && resultados.Count > 0 && otras == 0)
            {
                r.HuboCierre = true;                                          // póliza de cierre: no cambia el patrimonio
                continue;
            }

            foreach (var g in resultados.GroupBy(m => m.Cuenta))
            {
                DeResultado(g.Key, Math.Round(g.Sum(m => m.Haber - m.Debe), 2), p);
            }

            foreach (var g in patrimonio.GroupBy(m => TipoDe(m.Cuenta, restricciones)))
            {
                var importe = Math.Round(g.Sum(m => m.Haber - m.Debe), 2);
                if (importe == 0)
                {
                    continue;
                }

                if (otras == 0 && resultados.Count == 0)
                {
                    r.Movimientos.Add(new Movimiento(g.Key, Reclasificaciones, "Reclasificaciones entre tipos de patrimonio (restricciones liberadas o impuestas)", "reclasificacion", importe, p));
                }
                else
                {
                    r.Movimientos.Add(importe > 0
                        ? new Movimiento(g.Key, Aportaciones, "Aportaciones de los patrocinadores al patrimonio", "patrimonio", importe, p)
                        : new Movimiento(g.Key, OtrosDelPatrimonio, "Otras disminuciones del patrimonio", "patrimonio", importe, p));
                }
            }
        }

        return r;
    }
}
