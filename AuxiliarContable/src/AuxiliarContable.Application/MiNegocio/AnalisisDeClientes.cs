using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los números de cada cliente del negocio, de sus pólizas (sin IA). Es el espejo de <see cref="AnalisisDeProveedores"/>:
/// - Venta: póliza con su RFC que abona a ingresos (4xx). Lo vendido es lo abonado a ingresos (sin IVA); es a crédito
///   si carga a clientes (105), de contado si entra directo al banco o la caja.
/// - Cobro: póliza que abona a clientes (105) y carga a banco o caja. Un abono a 105 sin banco (nota de crédito,
///   devolución, condonación) baja el saldo pero no cuenta como cobro para los días.
/// - Días de cobro y antigüedad de la cartera: las ventas a crédito se van saldando en orden (PEPS).
/// </summary>
public static class AnalisisDeClientes
{
    public sealed class Calculo
    {
        public string Rfc { get; init; } = "";
        public string Nombre { get; set; } = "";
        public decimal VentasDelAnio { get; set; }
        public decimal ACreditoDelAnio { get; set; }
        public decimal DeContadoDelAnio { get; set; }
        public decimal CobradoEnElAnio { get; set; }
        public decimal Saldo { get; set; }
        public int? DiasPromedioDeCobro { get; set; }
        public List<AnalisisDeProveedores.Pieza> Pendientes { get; } = [];
        public List<(int Dias, decimal Importe)> Cobrados { get; } = [];
        public SortedDictionary<int, (decimal Ventas, decimal Cobros)> PorMes { get; } = [];
        public List<AnalisisDeProveedores.OperacionCalculada> Operaciones { get; } = [];

        public decimal PorcentajeACredito => VentasDelAnio == 0 ? 0 : Math.Round(ACreditoDelAnio / (ACreditoDelAnio + DeContadoDelAnio) * 100, 1);
    }

    private static bool EsClientes(string cuenta) => cuenta.StartsWith("105", StringComparison.Ordinal);

    private static bool EsDinero(string cuenta) => cuenta.StartsWith("101", StringComparison.Ordinal) || cuenta.StartsWith("102", StringComparison.Ordinal);

    private static bool EsIngreso(string cuenta) => cuenta.Length > 0 && cuenta[0] == '4';

    public static Dictionary<string, Calculo> Calcular(IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, int anio, int mes, Func<string, string> nombreDe)
    {
        var desde = anio * 100 + 1;
        var porRfc = new Dictionary<string, Calculo>(StringComparer.Ordinal);
        foreach (var p in polizas.Where(p => !string.IsNullOrWhiteSpace(p.Poliza.Rfc))
                     .OrderBy(p => p.Clave).ThenBy(p => p.Poliza.Fecha, StringComparer.Ordinal).ThenBy(p => p.Poliza.Numero))
        {
            var movs = p.Poliza.Movimientos;
            var vendido = movs.Where(m => m.Haber > 0 && EsIngreso(m.Cuenta)).Sum(m => m.Haber) - movs.Where(m => m.Debe > 0 && EsIngreso(m.Cuenta)).Sum(m => m.Debe);
            var cargoAClientes = movs.Where(m => EsClientes(m.Cuenta)).Sum(m => m.Debe);
            var abonoAClientes = movs.Where(m => EsClientes(m.Cuenta)).Sum(m => m.Haber);
            var entradaDeDinero = movs.Where(m => EsDinero(m.Cuenta)).Sum(m => m.Debe);
            if (vendido == 0 && cargoAClientes == 0 && abonoAClientes == 0)
            {
                continue;       // no es una operación con un cliente (compra, gasto…)
            }

            var rfc = p.Poliza.Rfc!.Trim().ToUpperInvariant();
            var c = porRfc.TryGetValue(rfc, out var x) ? x : porRfc[rfc] = new Calculo { Rfc = rfc };
            if (c.Nombre.Length == 0)
            {
                c.Nombre = nombreDe(p.Poliza.Concepto);
            }

            var fecha = AnalisisDeProveedores.FechaDe(p);
            var delAnio = p.Clave >= desde;
            c.Saldo += cargoAClientes - abonoAClientes;
            if (vendido > 0)
            {
                var forma = cargoAClientes > 0 ? "credito" : "contado";
                if (cargoAClientes > 0)
                {
                    c.Pendientes.Add(new AnalisisDeProveedores.Pieza(fecha, cargoAClientes));
                }

                if (delAnio)
                {
                    c.VentasDelAnio += vendido;
                    if (forma == "credito")
                    {
                        c.ACreditoDelAnio += vendido;
                    }
                    else
                    {
                        c.DeContadoDelAnio += vendido;
                    }
                }

                Suma(c, p.Clave, vendido, 0);
                c.Operaciones.Add(new AnalisisDeProveedores.OperacionCalculada(p, fecha, "venta", forma, vendido));
            }
            else if (abonoAClientes > 0)
            {
                Saldar(c, abonoAClientes, entradaDeDinero > 0 ? fecha : null);
                if (entradaDeDinero > 0)
                {
                    if (delAnio)
                    {
                        c.CobradoEnElAnio += abonoAClientes;
                    }

                    Suma(c, p.Clave, 0, abonoAClientes);
                }

                c.Operaciones.Add(new AnalisisDeProveedores.OperacionCalculada(p, fecha, entradaDeDinero > 0 ? "cobro" : "otro", null, abonoAClientes));
            }
            else
            {
                c.Operaciones.Add(new AnalisisDeProveedores.OperacionCalculada(p, fecha, "otro", null, cargoAClientes + Math.Abs(vendido)));
            }
        }

        foreach (var c in porRfc.Values)
        {
            c.Saldo = Math.Round(c.Saldo, 2);
            c.VentasDelAnio = Math.Round(c.VentasDelAnio, 2);
            if (c.Cobrados.Count > 0)
            {
                c.DiasPromedioDeCobro = (int)Math.Round(c.Cobrados.Sum(x => x.Dias * x.Importe) / c.Cobrados.Sum(x => x.Importe));
            }

            foreach (var k in c.PorMes.Keys.Where(k => k <= (anio - 1) * 100 + mes).ToList())
            {
                c.PorMes.Remove(k);
            }
        }

        return porRfc.Where(kv => kv.Value.VentasDelAnio != 0 || kv.Value.Saldo != 0 || kv.Value.CobradoEnElAnio != 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    private static void Saldar(Calculo c, decimal importe, DateOnly? cobradoEl)
    {
        while (importe > 0.005m && c.Pendientes.Count > 0)
        {
            var p = c.Pendientes[0];
            var aplica = Math.Min(p.Importe, importe);
            if (cobradoEl is { } f)
            {
                c.Cobrados.Add((Math.Max(0, f.DayNumber - p.Fecha.DayNumber), aplica));
            }

            importe -= aplica;
            if (p.Importe - aplica <= 0.005m)
            {
                c.Pendientes.RemoveAt(0);
            }
            else
            {
                c.Pendientes[0] = p with { Importe = p.Importe - aplica };
            }
        }
    }

    private static void Suma(Calculo c, int clave, decimal ventas, decimal cobros)
    {
        var x = c.PorMes.GetValueOrDefault(clave);
        c.PorMes[clave] = (x.Ventas + ventas, x.Cobros + cobros);
    }

    /// <summary>Lo que sigue sin cobrarse de las ventas a crédito, por antigüedad al cierre del mes.</summary>
    public static List<(string Tramo, decimal Importe)> Antiguedad(Calculo c, int anio, int mes)
    {
        var corte = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var tramos = new (string Tramo, int Hasta)[] { ("0 a 30 días", 30), ("31 a 60 días", 60), ("61 a 90 días", 90), ("Más de 90 días", int.MaxValue) };
        return tramos.Select((t, i) => (t.Tramo, Math.Round(c.Pendientes
            .Where(p => corte.DayNumber - p.Fecha.DayNumber <= t.Hasta && (i == 0 || corte.DayNumber - p.Fecha.DayNumber > tramos[i - 1].Hasta))
            .Sum(p => p.Importe), 2))).ToList();
    }
}
