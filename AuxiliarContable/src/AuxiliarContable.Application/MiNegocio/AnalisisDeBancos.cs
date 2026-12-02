using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El dinero del negocio (caja 101 y bancos 102), de sus pólizas y sin IA:
/// - Entradas y salidas de cada mes y el saldo al cierre (con los saldos de apertura).
/// - A dónde se va (salidas) y de dónde viene (entradas), según la otra cuenta de la póliza: proveedores, nómina,
///   impuestos, gastos, activo fijo, créditos, socios… Un traspaso entre cuentas propias no cuenta como entrada ni salida.
/// - Comisiones e intereses bancarios del año (701.04-701.10).
/// </summary>
public static class AnalisisDeBancos
{
    public sealed record Flujo(int Clave, decimal Entradas, decimal Salidas, decimal Saldo);

    public sealed class Calculo
    {
        public decimal Saldo { get; set; }
        public List<Flujo> PorMes { get; } = [];
        public Dictionary<string, decimal> Salidas { get; } = [];
        public Dictionary<string, decimal> Entradas { get; } = [];
        public decimal Comisiones { get; set; }
        public decimal Intereses { get; set; }

        /// <summary>Salida promedio por día de los últimos tres meses (sin traspasos).</summary>
        public decimal GastoDiario { get; set; }
    }

    public static bool EsDinero(string cuenta) => cuenta.StartsWith("101", StringComparison.Ordinal) || cuenta.StartsWith("102", StringComparison.Ordinal);

    /// <summary>A qué se fue (o de dónde vino) el dinero, por la cuenta de contrapartida.</summary>
    public static string Destino(string cuenta, string nombre, bool salida)
    {
        var r = cuenta.Split('.')[0];
        var n = nombre.ToLowerInvariant();
        if (EsDinero(cuenta))
        {
            return "Traspasos entre tus cuentas";
        }

        if (n.Contains("sueldo") || n.Contains("salario") || n.Contains("nómina") || n.Contains("nomina") || r is "210")
        {
            return "Nómina";
        }

        return (r, salida) switch
        {
            ("201" or "202", true) => "Proveedores",
            ("205", true) => "Acreedores diversos",
            ("120", true) => "Anticipos a proveedores",
            ("105", false) => "Cobros a clientes",
            ("206", false) => "Anticipos de clientes",
            (_, false) when r[0] == '4' => "Ventas de contado",
            ("211" or "213" or "216" or "208" or "209" or "212" or "207", _) or ("113" or "114" or "110" or "111" or "112", _) => "Impuestos y cuotas (IMSS, SAT, estado)",
            _ when r == "701" => "Intereses y comisiones bancarias",
            _ when r == "702" => "Intereses ganados",
            _ when r[0] == '6' || r[0] == '5' => "Gastos pagados directamente",
            _ when string.CompareOrdinal(r, "151") >= 0 && string.CompareOrdinal(r, "170") <= 0 => "Activo fijo",
            _ when r[0] == '2' => salida ? "Pago de créditos y préstamos" : "Préstamos y créditos recibidos",
            _ when r[0] == '3' => salida ? "Retiros de los socios" : "Aportaciones de los socios",
            _ => "Otros",
        };
    }

    /// <param name="saldoInicial">Saldo de 101 y 102 al empezar (apertura), en sentido deudor.</param>
    public static Calculo Calcular(IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, decimal saldoInicial, int anio, int mes, Func<string, string> nombreDeCuenta)
    {
        var c = new Calculo();
        var desde = anio * 100 + 1;
        var corte = anio * 100 + mes;
        var porMes = new SortedDictionary<int, (decimal Entradas, decimal Salidas)>();
        var saldo = saldoInicial;
        foreach (var p in polizas.Where(p => p.Clave <= corte).OrderBy(p => p.Clave))
        {
            var movs = p.Poliza.Movimientos;
            var entra = movs.Where(m => EsDinero(m.Cuenta)).Sum(m => m.Debe);
            var sale = movs.Where(m => EsDinero(m.Cuenta)).Sum(m => m.Haber);
            if (entra == 0 && sale == 0)
            {
                continue;
            }

            saldo += entra - sale;
            var neto = entra - sale;
            var otras = movs.Where(m => !EsDinero(m.Cuenta)).ToList();
            if (otras.Count == 0)
            {
                continue;       // traspaso entre cuentas propias: no es entrada ni salida
            }

            var x = porMes.GetValueOrDefault(p.Clave);
            porMes[p.Clave] = neto >= 0 ? (x.Entradas + neto, x.Salidas) : (x.Entradas, x.Salidas - neto);
            if (p.Clave < desde)
            {
                continue;
            }

            var salida = neto < 0;
            var principal = salida ? otras.OrderByDescending(m => m.Debe).First() : otras.OrderByDescending(m => m.Haber).First();
            var destino = Destino(principal.Cuenta, nombreDeCuenta(principal.Cuenta), salida);
            var dic = salida ? c.Salidas : c.Entradas;
            dic[destino] = dic.GetValueOrDefault(destino) + Math.Abs(neto);
            c.Comisiones += movs.Where(m => m.Cuenta.StartsWith("701.10", StringComparison.Ordinal)).Sum(m => m.Debe - m.Haber);
            c.Intereses += movs.Where(m => string.CompareOrdinal(m.Cuenta, "701.04") >= 0 && string.CompareOrdinal(m.Cuenta, "701.10") < 0)
                .Sum(m => m.Debe - m.Haber);
        }

        c.Saldo = Math.Round(saldo, 2);
        // Los últimos doce meses, con el saldo al cierre de cada uno
        var acumulado = saldoInicial;
        foreach (var (clave, (e, s)) in porMes)
        {
            acumulado += e - s;
            if (clave > (anio - 1) * 100 + mes)
            {
                c.PorMes.Add(new Flujo(clave, Math.Round(e, 2), Math.Round(s, 2), Math.Round(acumulado, 2)));
            }
        }

        // Salida promedio por día: los tres meses al cierre (los que tengan movimiento)
        var tres = Enumerable.Range(0, 3).Select(i => new DateOnly(anio, mes, 1).AddMonths(-i)).Select(f => f.Year * 100 + f.Month).ToHashSet();
        var ultimos = porMes.Where(kv => tres.Contains(kv.Key)).Select(kv => kv.Value.Salidas).ToList();
        c.GastoDiario = ultimos.Count == 0 ? 0 : Math.Round(ultimos.Sum() / (30m * ultimos.Count), 2);
        c.Comisiones = Math.Round(c.Comisiones, 2);
        c.Intereses = Math.Round(c.Intereses, 2);
        return c;
    }
}
