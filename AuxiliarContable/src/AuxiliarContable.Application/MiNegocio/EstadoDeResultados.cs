using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de resultado integral con la estructura de la NIF B-3 vigente (clasificación por función), de las pólizas y
/// sin IA: cada rubro del código agrupador cae en un renglón (ventas netas, costo de ventas, gastos generales, otros
/// ingresos y gastos, resultado integral de financiamiento, participación en otras entidades, impuestos a la utilidad) y
/// de ahí salen los niveles de utilidad. Los importes se guardan con su efecto en la utilidad (haber − debe).
/// </summary>
public static class EstadoDeResultados
{
    /// <param name="Acreedor">El renglón se presenta en sentido acreedor (ingresos o neto); si no, deudor (costo o gasto que resta).</param>
    public sealed record Renglon(string Clave, string Nombre, bool Acreedor, string Explicacion);

    public static readonly IReadOnlyList<Renglon> Renglones =
    [
        new("ingresos", "Ventas o ingresos, netos", true, "Lo que vendiste o cobraste por tus servicios, menos devoluciones, descuentos y bonificaciones."),
        new("costo", "Costo de ventas", false, "Lo que te costó lo que vendiste: la mercancía, o en producción la materia prima, la mano de obra directa y los gastos de fabricación."),
        new("gastos", "Gastos generales", false, "Lo que cuesta operar: venta, administración, la PTU, la depreciación y la amortización."),
        new("otros", "Otros ingresos y gastos, neto", true, "Lo que no es de la operación normal: ventas de activo fijo, estímulos fiscales, otros productos y gastos."),
        new("rif", "Resultado integral de financiamiento", true, "Intereses a favor y a cargo, comisiones bancarias y diferencias cambiarias."),
        new("participacion", "Participación en la utilidad o pérdida neta de otras entidades", true, "Tu parte de las utilidades o pérdidas de las subsidiarias y asociadas."),
        new("impuestos", "Impuestos a la utilidad", false, "El ISR del ejercicio, causado y diferido."),
    ];

    public static Renglon DelRenglon(string clave) => Renglones.First(r => r.Clave == clave);

    /// <summary>El renglón de un rubro del código agrupador («402», «613»…); por su primer dígito si no está en la tabla.</summary>
    public static string RenglonDe(string rubro) => rubro switch
    {
        "401" or "402" => "ingresos",
        "403" or "505" or "703" or "704" => "otros",
        "501" or "502" or "503" or "504" or "604" or "605" => "costo",
        "601" or "602" or "603" or "606" or "607" or "610" or "612" or "613" or "614" => "gastos",
        "608" or "609" => "participacion",
        "611" => "impuestos",
        "701" or "702" => "rif",
        _ => rubro.Length == 0 ? "otros" : rubro[0] switch { '4' => "ingresos", '5' => "costo", '6' => "gastos", _ => "otros" },
    };

    /// <summary>Si el rubro es de los que el código agrupador ubica en un renglón; los demás se asignan por su primer dígito.</summary>
    public static bool Conocido(string rubro) =>
        rubro is "401" or "402" or "403" or "505" or "703" or "704" or "501" or "502" or "503" or "504" or "604" or "605" or "601" or "602"
            or "603" or "606" or "607" or "610" or "612" or "613" or "614" or "608" or "609" or "611" or "701" or "702";

    /// <summary>Lo de una cuenta en el periodo: efecto en la utilidad (haber − debe) del mes y del acumulado del año.</summary>
    public sealed class Importe
    {
        public decimal DelMes { get; set; }
        public decimal Acumulado { get; set; }
    }

    /// <summary>
    /// Suma por cuenta de resultados (4 a 7) el mes y lo acumulado de enero al mes. <paramref name="aperturaDelAnio"/> son
    /// los saldos de apertura de cuentas de resultados cuando la apertura es a mitad del año (traen enero a su mes).
    /// </summary>
    public static Dictionary<string, Importe> Calcular(IEnumerable<(int Clave, string Cuenta, decimal Debe, decimal Haber)> movimientos,
        int anio, int mes, IEnumerable<(string Cuenta, decimal Debe, decimal Haber)>? aperturaDelAnio = null)
    {
        var desde = anio * 100 + 1;
        var corte = anio * 100 + mes;
        var porCuenta = new Dictionary<string, Importe>(StringComparer.Ordinal);
        Importe De(string cuenta) => porCuenta.TryGetValue(cuenta, out var x) ? x : porCuenta[cuenta] = new Importe();
        foreach (var m in movimientos.Where(m => m.Clave >= desde && m.Clave <= corte && EsDeResultados(m.Cuenta)))
        {
            var i = De(m.Cuenta);
            i.Acumulado += m.Haber - m.Debe;
            if (m.Clave == corte)
            {
                i.DelMes += m.Haber - m.Debe;
            }
        }

        foreach (var a in (aperturaDelAnio ?? []).Where(a => EsDeResultados(a.Cuenta)))
        {
            De(a.Cuenta).Acumulado += a.Haber - a.Debe;
        }

        foreach (var i in porCuenta.Values)
        {
            i.DelMes = Math.Round(i.DelMes, 2);
            i.Acumulado = Math.Round(i.Acumulado, 2);
        }

        return porCuenta;
    }

    public static bool EsDeResultados(string cuenta) => cuenta.Length > 0 && cuenta[0] is '4' or '5' or '6' or '7';

    /// <summary>Los niveles de utilidad a partir del efecto (haber − debe) de cada renglón.</summary>
    public sealed record Niveles(decimal Ventas, decimal Bruta, decimal Operacion, decimal AntesDeImpuestos, decimal Neta);

    public static Niveles Utilidades(IReadOnlyDictionary<string, decimal> efecto)
    {
        decimal E(string r) => efecto.GetValueOrDefault(r);
        var bruta = E("ingresos") + E("costo");
        var operacion = bruta + E("gastos") + E("otros");
        var antes = operacion + E("rif") + E("participacion");
        return new Niveles(E("ingresos"), Math.Round(bruta, 2), Math.Round(operacion, 2), Math.Round(antes, 2), Math.Round(antes + E("impuestos"), 2));
    }
}
