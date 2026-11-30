using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Lo que el negocio paga de renta a cada arrendador, de sus pólizas y sin IA:
/// - Renta: cargos a cuentas de gasto o costo de arrendamiento (601-604.45 a .47, o cualquier 5xx/6xx que se llame
///   «arrendamiento») en pólizas con el RFC del arrendador.
/// - IVA trasladado (118/119), retenciones (216.03 ISR por arrendamiento y 216.10 IVA), lo que se le debe (201 y 205),
///   el depósito en garantía (184.02) y lo pagado (salidas de caja y bancos).
/// - Retenciones esperadas cuando el negocio es persona moral y el arrendador persona física: 10 % de ISR sobre la renta
///   (art. 116 LISR) o 1.25 % si tributa en RESICO (art. 113-J LISR), y dos terceras partes del IVA (art. 1-A LIVA y 3-I-c
///   de su Reglamento).
/// - Meses sin renta registrada entre la primera renta y el mes de corte, y cuánto subió la renta en doce meses.
/// </summary>
public static class AnalisisDeArrendamientos
{
    public const decimal TasaIsr = 0.10m;
    public const decimal TasaIsrResico = 0.0125m;

    public sealed class Calculo
    {
        public string Rfc { get; init; } = "";
        public string Nombre { get; set; } = "";
        public SortedDictionary<int, decimal> RentaPorMes { get; } = [];
        public decimal RentaDelAnio { get; set; }

        /// <summary>La renta del año cargada a costo (5xx: el local se usa para producir o dar el servicio).</summary>
        public decimal EnCosto { get; set; }

        /// <summary>La renta del año cargada a gasto (6xx: venta, administración…).</summary>
        public decimal EnGasto { get; set; }
        public decimal IvaDelAnio { get; set; }
        public decimal RetencionIsr { get; set; }
        public decimal RetencionIva { get; set; }
        public decimal Saldo { get; set; }
        public decimal Deposito { get; set; }
        public decimal PagadoEnElAnio { get; set; }
        public List<AnalisisDeProveedores.OperacionCalculada> Operaciones { get; } = [];

        public bool PersonaFisica => Rfc.Length == 13;

        /// <summary>La retención de ISR que se hizo sobre la renta del año (0.10, 0.0125…); null sin renta.</summary>
        public decimal? TasaRetenida => RentaDelAnio == 0 ? null : Math.Round(RetencionIsr / RentaDelAnio, 4);

        public bool EsResico => TasaRetenida is { } t && Math.Abs(t - TasaIsrResico) < 0.002m;
    }

    public static bool EsRenta(string cuenta, string nombre) =>
        cuenta.Length > 0 && cuenta[0] is '5' or '6' && nombre.Contains("arrendamiento", StringComparison.OrdinalIgnoreCase)
        && !nombre.Contains("depreciaci", StringComparison.OrdinalIgnoreCase);

    private static bool Empieza(string cuenta, string prefijo) => cuenta.StartsWith(prefijo, StringComparison.Ordinal);

    /// <summary>Clave del grupo de las rentas registradas en una cuenta declarada sin el RFC del arrendador en la póliza.</summary>
    public const string SinRfc = "";

    /// <param name="declarados">RFC que el negocio dijo que son sus arrendadores: todo gasto o costo en sus pólizas es renta.</param>
    /// <param name="cuentasDeRenta">Cuentas contables donde el negocio dijo que registra la renta (también sus subcuentas).</param>
    public static Dictionary<string, Calculo> Calcular(IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, int anio, int mes,
        Func<string, string> nombreDeCuenta, Func<string, string> nombreDelTercero, IReadOnlySet<string>? declarados = null,
        IReadOnlyCollection<string>? cuentasDeRenta = null)
    {
        var corte = anio * 100 + mes;
        var desde = anio * 100 + 1;
        declarados ??= new HashSet<string>();
        cuentasDeRenta ??= [];
        static string RfcDe(AnalisisDeProveedores.PolizaDelLibro p) => (p.Poliza.Rfc ?? "").Trim().ToUpperInvariant();
        bool EnCuentaDeRenta(string cuenta) => cuentasDeRenta.Any(c => cuenta == c || cuenta.StartsWith(c + ".", StringComparison.Ordinal));
        bool EsRentaDe(string rfc, string cuenta) => EsRenta(cuenta, nombreDeCuenta(cuenta)) || EnCuentaDeRenta(cuenta)
            || (declarados.Contains(rfc) && cuenta.Length > 0 && cuenta[0] is '5' or '6'
                && !nombreDeCuenta(cuenta).Contains("depreciaci", StringComparison.OrdinalIgnoreCase));

        // Las pólizas sin RFC solo cuentan si cargan a una cuenta que el negocio dijo que es de renta
        var lista = polizas.Where(p => p.Clave <= corte
                                       && (RfcDe(p).Length > 0 || p.Poliza.Movimientos.Any(m => m.Debe > 0 && EnCuentaDeRenta(m.Cuenta))))
            .OrderBy(p => p.Clave).ToList();
        // Primero, quiénes son arrendadores: los declarados y los que tienen al menos una renta
        var arrendadores = lista.Where(p => p.Poliza.Movimientos.Any(m => m.Debe > 0 && EsRentaDe(RfcDe(p), m.Cuenta)))
            .Select(RfcDe).Concat(declarados).ToHashSet(StringComparer.Ordinal);
        var porRfc = new Dictionary<string, Calculo>(StringComparer.Ordinal);
        foreach (var p in lista)
        {
            var rfc = RfcDe(p);
            if (!arrendadores.Contains(rfc))
            {
                continue;
            }

            var c = porRfc.TryGetValue(rfc, out var x) ? x : porRfc[rfc] = new Calculo { Rfc = rfc };
            if (c.Nombre.Length == 0 && rfc.Length > 0)
            {
                c.Nombre = nombreDelTercero(p.Poliza.Concepto);
            }

            var movs = p.Poliza.Movimientos;
            var renta = movs.Where(m => EsRentaDe(rfc, m.Cuenta)).Sum(m => m.Debe - m.Haber);
            var delAnio = p.Clave >= desde;
            c.Saldo += movs.Where(m => Empieza(m.Cuenta, "201") || Empieza(m.Cuenta, "205")).Sum(m => m.Haber - m.Debe);
            c.Deposito += movs.Where(m => Empieza(m.Cuenta, "184.02")).Sum(m => m.Debe - m.Haber);
            var pagado = movs.Where(m => AnalisisDeBancos.EsDinero(m.Cuenta)).Sum(m => m.Haber - m.Debe);
            var esDeposito = renta == 0 && movs.Any(m => Empieza(m.Cuenta, "184.02"));
            if (renta != 0)
            {
                c.RentaPorMes[p.Clave] = c.RentaPorMes.GetValueOrDefault(p.Clave) + renta;
            }

            if (delAnio)
            {
                c.RentaDelAnio += renta;
                c.EnCosto += movs.Where(m => m.Cuenta.StartsWith('5') && EsRentaDe(rfc, m.Cuenta)).Sum(m => m.Debe - m.Haber);
                c.EnGasto += movs.Where(m => m.Cuenta.StartsWith('6') && EsRentaDe(rfc, m.Cuenta)).Sum(m => m.Debe - m.Haber);
                if (renta != 0)
                {
                    c.IvaDelAnio += movs.Where(m => Empieza(m.Cuenta, "118") || Empieza(m.Cuenta, "119")).Sum(m => m.Debe - m.Haber);
                }

                c.RetencionIsr += movs.Where(m => Empieza(m.Cuenta, "216.03")).Sum(m => m.Haber - m.Debe);
                c.RetencionIva += movs.Where(m => Empieza(m.Cuenta, "216.10")).Sum(m => m.Haber - m.Debe);
                c.PagadoEnElAnio += esDeposito ? 0 : Math.Max(0, pagado);
            }

            var tipo = renta != 0 ? "renta" : esDeposito ? "deposito" : pagado > 0 ? "pago" : "otro";
            c.Operaciones.Add(new AnalisisDeProveedores.OperacionCalculada(p, AnalisisDeProveedores.FechaDe(p), tipo, null,
                renta != 0 ? renta : Math.Abs(pagado) > 0 ? Math.Abs(pagado) : movs.Sum(m => m.Debe)));
        }

        foreach (var c in porRfc.Values)
        {
            c.RentaDelAnio = Math.Round(c.RentaDelAnio, 2);
            c.EnCosto = Math.Round(c.EnCosto, 2);
            c.EnGasto = Math.Round(c.EnGasto, 2);
            c.IvaDelAnio = Math.Round(c.IvaDelAnio, 2);
            c.RetencionIsr = Math.Round(c.RetencionIsr, 2);
            c.RetencionIva = Math.Round(c.RetencionIva, 2);
            c.Saldo = Math.Round(c.Saldo, 2);
            c.Deposito = Math.Round(c.Deposito, 2);
            c.PagadoEnElAnio = Math.Round(c.PagadoEnElAnio, 2);
        }

        return porRfc;
    }

    /// <summary>La renta del último mes con renta (la vigente).</summary>
    public static (int Clave, decimal Renta)? Vigente(Calculo c) =>
        c.RentaPorMes.Count == 0 ? null : (c.RentaPorMes.Keys.Max(), Math.Round(c.RentaPorMes[c.RentaPorMes.Keys.Max()], 2));

    /// <summary>Cuánto subió la renta (en %) entre la primera y la última de los doce meses al corte; null si hay una sola.</summary>
    public static decimal? Aumento(Calculo c, int anio, int mes)
    {
        var inicio = Clave(anio, mes, -11);
        var meses = c.RentaPorMes.Where(kv => kv.Key >= inicio && kv.Value > 0).ToList();
        if (meses.Count < 2 || meses[0].Value == 0)
        {
            return null;
        }

        return Math.Round((meses[^1].Value - meses[0].Value) / meses[0].Value * 100, 1);
    }

    /// <summary>Los meses (AAAA-MM) sin renta registrada desde la primera renta de los doce meses hasta el corte.</summary>
    public static List<string> MesesSinRenta(Calculo c, int anio, int mes)
    {
        var inicio = Clave(anio, mes, -11);
        var primera = c.RentaPorMes.Keys.Where(k => k >= inicio).DefaultIfEmpty(0).Min();
        if (primera == 0)
        {
            return [];
        }

        var faltan = new List<string>();
        for (var i = 11; i >= 0; i--)
        {
            var k = Clave(anio, mes, -i);
            if (k >= primera && c.RentaPorMes.GetValueOrDefault(k) == 0)
            {
                faltan.Add($"{k / 100}-{k % 100:00}");
            }
        }

        return faltan;
    }

    /// <summary>
    /// Lo que se debió retener en el año (persona moral que paga a persona física): ISR al 10 % (o al 1.25 % si lo retenido
    /// corresponde a RESICO) y dos terceras partes del IVA. Cero si no aplica.
    /// </summary>
    public static (decimal Isr, decimal Iva) Esperado(Calculo c, bool clienteEsMoral) =>
        !clienteEsMoral || !c.PersonaFisica
            ? (0, 0)
            : (Math.Round(c.RentaDelAnio * (c.EsResico ? TasaIsrResico : TasaIsr), 2), Math.Round(c.IvaDelAnio * 2 / 3, 2));

    private static int Clave(int anio, int mes, int meses)
    {
        var f = new DateOnly(anio, mes, 1).AddMonths(meses);
        return f.Year * 100 + f.Month;
    }
}
