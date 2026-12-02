using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AuxiliarContable.MotorFiscal;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los números de cada proveedor, de sus pólizas (sin IA):
/// - Compra: póliza con su RFC que carga a inventario, costo, gasto, activo fijo o anticipo. Lo comprado es lo cargado a
///   esas cuentas (sin IVA); es a crédito si abona a proveedores (201), de contado si sale directo del banco o la caja.
/// - Pago: póliza que carga a proveedores (201) y abona a banco o caja. Un cargo a 201 sin banco (nota de crédito,
///   devolución, compensación) baja el saldo pero no cuenta como pago para los días.
/// - Días de pago y antigüedad: las compras a crédito se van liquidando en orden (primeras entradas, primeras salidas).
/// - Tipo: según la cuenta donde quedó lo comprado: lo que vende o fabrica (inventario, costo), gasto de operación,
///   activo fijo, financiero o anticipo.
/// </summary>
public static class AnalisisDeProveedores
{
    public sealed record PolizaDelLibro(int Clave, PolizaContable Poliza);

    public sealed record Pieza(DateOnly Fecha, decimal Importe);

    public sealed record OperacionCalculada(PolizaDelLibro P, DateOnly Fecha, string Tipo, string? Forma, decimal Importe);

    public sealed class Calculo
    {
        public string Rfc { get; init; } = "";
        public string Nombre { get; set; } = "";
        public decimal ComprasDelAnio { get; set; }
        public decimal ACreditoDelAnio { get; set; }
        public decimal DeContadoDelAnio { get; set; }
        public decimal PagadoEnElAnio { get; set; }
        public decimal Saldo { get; set; }
        public int? DiasPromedioDePago { get; set; }
        public List<Pieza> Pendientes { get; } = [];

        /// <summary>Lo pagado de cada compra a crédito y en cuántos días (para el promedio ponderado).</summary>
        public List<(int Dias, decimal Importe)> Pagados { get; } = [];
        public Dictionary<string, decimal> PorTipo { get; } = [];
        public Dictionary<string, HashSet<string>> CuentasPorTipo { get; } = [];
        public SortedDictionary<int, (decimal Compras, decimal Pagos)> PorMes { get; } = [];
        public List<OperacionCalculada> Operaciones { get; } = [];

        public string Tipo => PorTipo.Count == 0 ? "otro" : PorTipo.MaxBy(x => x.Value).Key;
        public decimal PorcentajeACredito => ComprasDelAnio == 0 ? 0 : Math.Round(ACreditoDelAnio / (ACreditoDelAnio + DeContadoDelAnio) * 100, 1);
    }

    public static readonly IReadOnlyDictionary<string, (string Nombre, string Explicacion)> Tipos = new Dictionary<string, (string, string)>
    {
        ["insumo"] = ("Lo que vende o fabrica", "Mercancía para revender o materia prima: va al inventario o al costo de lo vendido (NIF C-4). Es donde más pesa el precio y la rotación."),
        ["gasto"] = ("Gasto de operación", "Lo que se consume para operar (renta, servicios, papelería, mantenimiento): va a gastos."),
        ["activo_fijo"] = ("Activo fijo", "Equipo, mobiliario, vehículos o construcciones: se deprecian en varios años (NIF C-6)."),
        ["financiero"] = ("Financiero", "Intereses, comisiones bancarias u otros costos de financiamiento."),
        ["anticipo"] = ("Anticipo", "Se le pagó antes de recibir el bien o servicio (NIF C-5)."),
        ["otro"] = ("Otro", "Cargos a otras cuentas."),
    };

    /// <summary>A qué tipo de compra va una cuenta cargada; null si es IVA, banco, caja o una cuenta por pagar.</summary>
    public static string? TipoDeCuenta(string cuenta)
    {
        var r = cuenta.Split('.')[0];
        // Dinero, cuentas por cobrar (clientes, deudores), impuestos a favor y pasivos no son «lo comprado»
        if (r.Length < 3 || r.StartsWith('2') || (string.CompareOrdinal(r, "101") >= 0 && string.CompareOrdinal(r, "114") <= 0)
            || r is "118" or "119")
        {
            return null;
        }

        return r switch
        {
            "115" or "116" => "insumo",
            "120" => "anticipo",
            _ when r[0] == '5' => "insumo",
            _ when r[0] == '6' => "gasto",
            _ when r[0] == '7' => "financiero",
            _ when string.CompareOrdinal(r, "151") >= 0 && string.CompareOrdinal(r, "170") <= 0 => "activo_fijo",
            _ when r[0] is '1' or '4' => "otro",
            _ => null,
        };
    }

    /// <summary>Lo que se le debe al tercero: proveedores (mercancía e insumos) o acreedores diversos (gastos, servicios e
    /// inversiones; el motor separa por la sustancia de cada compra).</summary>
    private static bool EsProveedores(string cuenta) =>
        cuenta.StartsWith("201", StringComparison.Ordinal) || cuenta.StartsWith("205", StringComparison.Ordinal);

    private static bool EsDinero(string cuenta) => cuenta.StartsWith("101", StringComparison.Ordinal) || cuenta.StartsWith("102", StringComparison.Ordinal);

    public static DateOnly FechaDe(PolizaDelLibro p) =>
        DateOnly.TryParseExact(p.Poliza.Fecha.Length >= 10 ? p.Poliza.Fecha[..10] : p.Poliza.Fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var f)
            ? f
            : new DateOnly(p.Clave / 100, p.Clave % 100, 1);

    /// <summary>
    /// Todos los proveedores con algo en el año o saldo al cierre. <paramref name="polizas"/>: las del libro hasta el mes
    /// (de cualquier año), ya sin repetir.
    /// </summary>
    public static Dictionary<string, Calculo> Calcular(IEnumerable<PolizaDelLibro> polizas, int anio, int mes, Func<string, string> nombreDe)
    {
        var desde = anio * 100 + 1;
        var porRfc = new Dictionary<string, Calculo>(StringComparer.Ordinal);
        foreach (var p in polizas.Where(p => !string.IsNullOrWhiteSpace(p.Poliza.Rfc))
                     .OrderBy(p => p.Clave).ThenBy(p => p.Poliza.Fecha, StringComparer.Ordinal).ThenBy(p => p.Poliza.Numero))
        {
            var rfc = p.Poliza.Rfc!.Trim().ToUpperInvariant();
            var c = porRfc.TryGetValue(rfc, out var x) ? x : porRfc[rfc] = new Calculo { Rfc = rfc };
            if (c.Nombre.Length == 0)
            {
                c.Nombre = nombreDe(p.Poliza.Concepto);
            }

            var fecha = FechaDe(p);
            var delAnio = p.Clave >= desde;
            var movs = p.Poliza.Movimientos;
            var abonoAProveedores = movs.Where(m => EsProveedores(m.Cuenta)).Sum(m => m.Haber);
            var cargoAProveedores = movs.Where(m => EsProveedores(m.Cuenta)).Sum(m => m.Debe);
            var salidaDeDinero = movs.Where(m => EsDinero(m.Cuenta)).Sum(m => m.Haber);
            c.Saldo += abonoAProveedores - cargoAProveedores;

            // Una venta (abona a ingresos) no es compra aunque cargue a otra cuenta
            var esVenta = movs.Any(m => m.Haber > 0 && m.Cuenta.StartsWith('4'));
            var comprado = esVenta ? [] : movs.Where(m => m.Debe > 0 && TipoDeCuenta(m.Cuenta) != null).ToList();
            if (comprado.Count > 0 && !p.Poliza.Concepto.StartsWith("Pago ·", StringComparison.Ordinal))
            {
                var importe = comprado.Sum(m => m.Debe);
                var forma = abonoAProveedores > 0 ? "credito" : "contado";
                if (abonoAProveedores > 0)
                {
                    c.Pendientes.Add(new Pieza(fecha, abonoAProveedores));
                }

                if (delAnio)
                {
                    c.ComprasDelAnio += importe;
                    if (forma == "credito")
                    {
                        c.ACreditoDelAnio += importe;
                    }
                    else
                    {
                        c.DeContadoDelAnio += importe;
                    }

                    foreach (var m in comprado)
                    {
                        var tipo = TipoDeCuenta(m.Cuenta)!;
                        c.PorTipo[tipo] = c.PorTipo.GetValueOrDefault(tipo) + m.Debe;
                        (c.CuentasPorTipo.TryGetValue(tipo, out var cs) ? cs : c.CuentasPorTipo[tipo] = []).Add(m.Cuenta);
                    }
                }

                Suma(c, p.Clave, importe, 0);
                c.Operaciones.Add(new OperacionCalculada(p, fecha, "compra", forma, importe));
            }
            else if (cargoAProveedores > 0)
            {
                // Se liquidan las compras a crédito más antiguas; con banco o caja cuenta para los días de pago.
                Liquidar(c, cargoAProveedores, salidaDeDinero > 0 ? fecha : null);
                if (salidaDeDinero > 0)
                {
                    if (delAnio)
                    {
                        c.PagadoEnElAnio += cargoAProveedores;
                    }

                    Suma(c, p.Clave, 0, cargoAProveedores);
                }

                c.Operaciones.Add(new OperacionCalculada(p, fecha, salidaDeDinero > 0 ? "pago" : "otro", null, cargoAProveedores));
            }
            else if (abonoAProveedores > 0)
            {
                c.Operaciones.Add(new OperacionCalculada(p, fecha, "otro", null, abonoAProveedores));
            }
        }

        foreach (var c in porRfc.Values)
        {
            c.Saldo = Math.Round(c.Saldo, 2);
            c.ComprasDelAnio = Math.Round(c.ComprasDelAnio, 2);
            if (c.Pagados.Count > 0)
            {
                c.DiasPromedioDePago = (int)Math.Round(c.Pagados.Sum(x => x.Dias * x.Importe) / c.Pagados.Sum(x => x.Importe));
            }

            // la gráfica: los últimos doce meses
            foreach (var k in c.PorMes.Keys.Where(k => k <= (anio - 1) * 100 + mes).ToList())
            {
                c.PorMes.Remove(k);
            }
        }

        // Solo los que tienen compras o pagos en el año, o saldo al cierre
        return porRfc.Where(kv => kv.Value.ComprasDelAnio != 0 || kv.Value.Saldo != 0 || kv.Value.PagadoEnElAnio != 0)
            .ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    private static void Liquidar(Calculo c, decimal importe, DateOnly? pagadoEl)
    {
        while (importe > 0.005m && c.Pendientes.Count > 0)
        {
            var p = c.Pendientes[0];
            var aplica = Math.Min(p.Importe, importe);
            if (pagadoEl is { } f)
            {
                c.Pagados.Add((Math.Max(0, f.DayNumber - p.Fecha.DayNumber), aplica));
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

    private static void Suma(Calculo c, int clave, decimal compras, decimal pagos)
    {
        var x = c.PorMes.GetValueOrDefault(clave);
        c.PorMes[clave] = (x.Compras + compras, x.Pagos + pagos);
    }

    /// <summary>Lo que sigue sin pagarse de las compras a crédito, por antigüedad al cierre del mes.</summary>
    public static List<(string Tramo, decimal Importe)> Antiguedad(Calculo c, int anio, int mes)
    {
        var corte = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var tramos = new (string Tramo, int Hasta)[] { ("0 a 30 días", 30), ("31 a 60 días", 60), ("61 a 90 días", 90), ("Más de 90 días", int.MaxValue) };
        return tramos.Select((t, i) => (t.Tramo, Math.Round(c.Pendientes
            .Where(p => corte.DayNumber - p.Fecha.DayNumber <= t.Hasta && (i == 0 || corte.DayNumber - p.Fecha.DayNumber > tramos[i - 1].Hasta))
            .Sum(p => p.Importe), 2))).ToList();
    }
}
