using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de flujos de efectivo (NIF B-2) de las pólizas, sin IA. El efectivo son caja y bancos (101 y 102, NIF C-1).
/// Método directo con los registros contables (B-2, 53.1.2 a): en cada póliza que mueve efectivo, lo que entra o sale se
/// reparte entre sus contrapartidas, y cada una cae en su actividad (operación, inversión o financiamiento) y concepto.
/// El IVA y las retenciones siguen a la contrapartida principal de su póliza (el IVA de una venta es cobro a clientes; el
/// de una compra de activo fijo, inversión). Además, la conciliación del método indirecto (B-2, 53.1.6): utilidad antes de
/// impuestos, partidas de inversión y financiamiento, cambios en el capital de trabajo y operaciones sin efectivo entre
/// actividades; da por construcción lo mismo que el directo. La suma de las tres actividades es el cambio en el efectivo.
/// </summary>
public static class FlujosDeEfectivo
{
    public const string Operacion = "operacion";
    public const string Inversion = "inversion";
    public const string Financiamiento = "financiamiento";

    public static bool EsEfectivo(string cuenta) => AnalisisDeBancos.EsDinero(cuenta);

    private static string Rubro(string cuenta)
    {
        var i = cuenta.IndexOf('.');
        return i < 0 ? cuenta : cuenta[..i];
    }

    private static bool EnRango(string rubro, int desde, int hasta) => int.TryParse(rubro, out var n) && n >= desde && n <= hasta;

    private static bool Tiene(string nombre, params string[] palabras) =>
        palabras.Any(p => nombre.Contains(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>Venta o baja de activo fijo (703/704 .01 a .18).</summary>
    private static bool VentaDeActivoFijo(string cuenta) =>
        (cuenta.StartsWith("703.", StringComparison.Ordinal) || cuenta.StartsWith("704.", StringComparison.Ordinal))
        && int.TryParse(cuenta[4..], out var s) && s is >= 1 and <= 18;

    /// <summary>Venta de acciones o partes sociales (703/704 .19 y .20).</summary>
    private static bool VentaDeAcciones(string cuenta) =>
        (cuenta.StartsWith("703.", StringComparison.Ordinal) || cuenta.StartsWith("704.", StringComparison.Ordinal))
        && int.TryParse(cuenta[4..], out var s) && s is 19 or 20;

    /// <summary>Intereses a cargo (701.04 a 701.09): van con el préstamo que los origina, en financiamiento (B-2, BC12-BC14).</summary>
    private static bool InteresACargo(string cuenta) =>
        cuenta.StartsWith("701.", StringComparison.Ordinal) && int.TryParse(cuenta[4..], out var s) && s is >= 4 and <= 9;

    /// <summary>
    /// La actividad y el grupo de una cuenta. En inversión y financiamiento el grupo se nombra después según el sentido del
    /// flujo (compra o venta, préstamo obtenido o pagado); en operación el grupo ya es el concepto.
    /// </summary>
    public static (string Actividad, string Grupo) Clasificar(string cuenta, string nombre)
    {
        var r = Rubro(cuenta);
        // Inversión
        if (EnRango(r, 151, 172) || r is "505" or "613" || VentaDeActivoFijo(cuenta))
        {
            return (Inversion, "activo_fijo");
        }

        if (r is "174" or "176" or "177" or "178" or "179" or "180" or "181" or "183" or "614")
        {
            return (Inversion, "intangibles");
        }

        if (r is "103" or "104" or "186" or "188" or "189" or "190" or "608" or "609" || VentaDeAcciones(cuenta))
        {
            return (Inversion, "inversiones");
        }

        // Financiamiento
        if (InteresACargo(cuenta))
        {
            return (Financiamiento, "intereses");
        }

        if (r.Length > 0 && r[0] == '3' || r == "214")
        {
            return (Financiamiento, "capital");
        }

        if (r.Length > 0 && r[0] == '2' && Tiene(nombre, "arrendamiento"))
        {
            return (Financiamiento, "arrendamiento");
        }

        if (r is "204" or "254" or "258" || r.Length > 0 && r[0] == '2' && Tiene(nombre, "préstamo", "prestamo", "crédito banc", "credito banc"))
        {
            return (Financiamiento, "prestamos");
        }

        // Operación
        if (r is "105" or "106" or "203" or "206" or "253" or "401" or "402")
        {
            return (Operacion, "cobros");
        }

        if (r is "611" or "114" || cuenta is "113.02" or "113.03" or "113.05" or "213.03")
        {
            return (Operacion, "isr");
        }

        if (r is "210" or "211" or "215" or "255" || cuenta is "216.01" or "216.02" or "216.11"
            || r.Length > 0 && r[0] is '5' or '6' && Tiene(nombre, "sueld", "salari", "compensac", "tiempos extra", "premios", "vacacion", "prima vacacional", "prima dominical",
                "primas de antigüedad", "días festivos", "gratificac", "aguinaldo", "indemniz", "destajo", "despensa", "fondo de ahorro", "ptu", "participación de los trabajadores",
                "estímulo al personal", "previsión social", "jubilación", "prestaciones al personal", "imss", "infonavit", "al sar", "asimilados", "mano de obra"))
        {
            return (Operacion, "empleados");
        }

        if (r is "113" or "118" or "119" or "207" or "208" or "209" or "212" or "213" or "216"
            || r.Length > 0 && r[0] is '5' or '6' && Tiene(nombre, "impuesto", "derechos", "recargos"))
        {
            return (Operacion, "impuestos");
        }

        if (r is "109" or "115" or "116" or "117" or "120" or "173" or "175" or "182" or "201" or "202" or "205" or "251" or "252"
            || r.Length > 0 && r[0] is '5' or '6')
        {
            return (Operacion, "proveedores");
        }

        return (Operacion, "otros");
    }

    /// <summary>IVA y retenciones: acompañan a la contrapartida principal de su póliza.</summary>
    public static bool Acompanante(string cuenta) =>
        Rubro(cuenta) is "118" or "119" or "207" or "208" or "209"
        || cuenta.StartsWith("216.", StringComparison.Ordinal) && cuenta is not ("216.01" or "216.02" or "216.11");

    /// <summary>El nombre que se presenta de cada grupo; en inversión y financiamiento, según entre o salga el efectivo.</summary>
    public static string Concepto(string actividad, string grupo, bool entra) => (actividad, grupo) switch
    {
        (Operacion, "cobros") => "Cobros a clientes",
        (Operacion, "proveedores") => "Pagos a proveedores de bienes y servicios",
        (Operacion, "empleados") => "Pagos a empleados",
        (Operacion, "isr") => "Impuestos a la utilidad pagados o recuperados",
        (Operacion, "impuestos") => "Otros impuestos pagados o recuperados",
        (Operacion, _) => "Otros cobros y pagos de operación",
        (Inversion, "activo_fijo") => entra ? "Venta de propiedades, planta y equipo" : "Adquisición de propiedades, planta y equipo",
        (Inversion, "intangibles") => entra ? "Venta de activos intangibles" : "Adquisición de activos intangibles y diferidos",
        (Inversion, _) => entra ? "Cobros de inversiones y préstamos otorgados" : "Inversiones en instrumentos, acciones y préstamos otorgados",
        (Financiamiento, "intereses") => "Intereses pagados",
        (Financiamiento, "capital") => entra ? "Aportaciones de capital" : "Dividendos, reembolsos de capital y retiros",
        (Financiamiento, "arrendamiento") => "Pagos de pasivos por arrendamiento",
        (Financiamiento, _) => entra ? "Préstamos obtenidos" : "Pagos de préstamos",
        _ => "Otros",
    };

    /// <summary>Un concepto del estado con su importe y las pólizas que lo forman (las más recientes primero).</summary>
    public sealed class ConceptoDeFlujo
    {
        public string Actividad { get; init; } = "";
        public string Nombre { get; init; } = "";
        public decimal Importe { get; set; }
        public List<(AnalisisDeProveedores.PolizaDelLibro Poliza, decimal Importe)> Polizas { get; } = [];
    }

    public sealed class Resultado
    {
        /// <summary>Por concepto (actividad + nombre), en el orden de la B-2.</summary>
        public List<ConceptoDeFlujo> Conceptos { get; } = [];

        public decimal Total(string actividad) => Math.Round(Conceptos.Where(c => c.Actividad == actividad).Sum(c => c.Importe), 2);

        /// <summary>Lo que entró menos lo que salió de caja y bancos en el periodo.</summary>
        public decimal CambioEnEfectivo { get; set; }

        /// <summary>La operación por el método indirecto: renglón y su importe; su suma es la operación del directo.</summary>
        public List<(string Nombre, decimal Importe)> Indirecto { get; } = [];
    }

    private static readonly string[] OrdenDeOperacion = ["cobros", "proveedores", "empleados", "isr", "impuestos", "otros"];

    /// <summary>Los flujos de las pólizas con clave AAAAMM entre <paramref name="desde"/> y <paramref name="hasta"/>.</summary>
    public static Resultado Calcular(IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, int desde, int hasta, Func<string, string> nombreDeCuenta)
    {
        var res = new Resultado();
        var porConcepto = new Dictionary<(string, string), ConceptoDeFlujo>();
        void Sumar(string actividad, string nombre, decimal importe, AnalisisDeProveedores.PolizaDelLibro p)
        {
            var c = porConcepto.TryGetValue((actividad, nombre), out var x) ? x : porConcepto[(actividad, nombre)] = new ConceptoDeFlujo { Actividad = actividad, Nombre = nombre };
            c.Importe += importe;
            c.Polizas.Add((p, Math.Round(importe, 2)));
        }

        // Para el indirecto
        decimal antes = 0, isr = 0, deInversion = 0, deFinanciamiento = 0, sinEfectivo = 0, acompananteFuera = 0;
        var capitalDeTrabajo = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var p in polizas.Where(p => p.Clave >= desde && p.Clave <= hasta))
        {
            var movs = p.Poliza.Movimientos.Where(m => m.Cuenta.Length > 0).ToList();
            var lineas = movs.Where(m => !EsEfectivo(m.Cuenta))
                .Select(m => (m.Cuenta, Flujo: m.Haber - m.Debe, Clase: Clasificar(m.Cuenta, nombreDeCuenta(m.Cuenta)))).ToList();
            var efectivo = movs.Where(m => EsEfectivo(m.Cuenta)).Sum(m => m.Debe - m.Haber);
            var conEfectivo = movs.Any(m => EsEfectivo(m.Cuenta));
            res.CambioEnEfectivo += efectivo;

            // Indirecto: resultados, capital de trabajo y lo que cruza actividades sin efectivo
            foreach (var l in lineas)
            {
                var r = Rubro(l.Cuenta);
                if (r.Length > 0 && r[0] is '4' or '5' or '6' or '7')
                {
                    if (r == "611")
                    {
                        isr += l.Flujo;
                    }
                    else
                    {
                        antes += l.Flujo;
                    }

                    if (l.Clase.Actividad == Inversion)
                    {
                        deInversion -= l.Flujo;
                    }
                    else if (l.Clase.Actividad == Financiamiento)
                    {
                        deFinanciamiento -= l.Flujo;
                    }
                }
                else if (l.Clase.Actividad == Operacion)
                {
                    var g = CapitalDeTrabajo(l.Cuenta, l.Clase.Grupo);
                    capitalDeTrabajo[g] = capitalDeTrabajo.GetValueOrDefault(g) + l.Flujo;
                }

                if (!conEfectivo && l.Clase.Actividad != Operacion)
                {
                    sinEfectivo += l.Flujo;
                }
            }

            if (!conEfectivo || lineas.Count == 0)
            {
                continue;
            }

            // Directo: el IVA y las retenciones siguen a la contrapartida principal
            var principales = lineas.Where(l => !Acompanante(l.Cuenta)).ToList();
            var principal = principales.Count == 0 ? ((string, string)?)null : principales.OrderByDescending(l => Math.Abs(l.Flujo)).First().Clase;
            var porGrupo = new Dictionary<(string Actividad, string Grupo), decimal>();
            foreach (var l in lineas)
            {
                var clase = Acompanante(l.Cuenta) && principal is { } pr ? pr : l.Clase;
                if (Acompanante(l.Cuenta) && clase.Item1 != Operacion)
                {
                    acompananteFuera += l.Flujo;
                }

                porGrupo[clase] = porGrupo.GetValueOrDefault(clase) + l.Flujo;
            }

            foreach (var ((actividad, grupo), importe) in porGrupo.Where(kv => kv.Value != 0))
            {
                Sumar(actividad, Concepto(actividad, grupo, importe > 0), importe, p);
            }
        }

        // En el orden de la B-2: operación (conceptos mínimos del método directo), inversión, financiamiento
        int Orden(ConceptoDeFlujo c) => c.Actividad switch
        {
            Operacion => Array.FindIndex(OrdenDeOperacion, g => Concepto(Operacion, g, true) == c.Nombre),
            Inversion => 100,
            _ => 200,
        };
        foreach (var c in porConcepto.Values)
        {
            c.Importe = Math.Round(c.Importe, 2);
            c.Polizas.Sort((a, b) => b.Poliza.Clave.CompareTo(a.Poliza.Clave));
        }

        res.Conceptos.AddRange(porConcepto.Values.Where(c => c.Importe != 0 || c.Polizas.Count > 0)
            .OrderBy(Orden).ThenBy(c => c.Importe > 0 ? 0 : 1).ThenBy(c => c.Nombre, StringComparer.Ordinal));
        res.CambioEnEfectivo = Math.Round(res.CambioEnEfectivo, 2);

        res.Indirecto.Add(("Utilidad (pérdida) antes de impuestos a la utilidad", Math.Round(antes, 2)));
        res.Indirecto.Add(("Partidas de inversión: depreciación, amortización, venta de activo fijo y participación en otras entidades", Math.Round(deInversion, 2)));
        res.Indirecto.Add(("Partidas de financiamiento: intereses a cargo", Math.Round(deFinanciamiento, 2)));
        res.Indirecto.Add(("Impuestos a la utilidad del periodo", Math.Round(isr, 2)));
        foreach (var g in OrdenDelCapitalDeTrabajo.Where(capitalDeTrabajo.ContainsKey))
        {
            res.Indirecto.Add((g, Math.Round(capitalDeTrabajo[g], 2)));
        }

        res.Indirecto.Add(("Operaciones sin efectivo entre actividades (compras de activo a crédito, intereses devengados…)", Math.Round(sinEfectivo, 2)));
        res.Indirecto.Add(("IVA y retenciones de compras de activo o de financiamientos (van en esas actividades)", Math.Round(-acompananteFuera, 2)));
        return res;
    }

    private static readonly string[] OrdenDelCapitalDeTrabajo =
    [
        "Cambio en clientes, anticipos de clientes y cuentas por cobrar", "Cambio en inventarios", "Cambio en anticipos y pagos anticipados",
        "Cambio en proveedores y acreedores", "Cambio en sueldos, cuotas y PTU por pagar", "Cambio en impuestos por pagar, a favor y acreditables",
        "Cambio en otras cuentas de operación",
    ];

    private static string CapitalDeTrabajo(string cuenta, string grupo)
    {
        var r = Rubro(cuenta);
        return grupo switch
        {
            "cobros" => OrdenDelCapitalDeTrabajo[0],
            "empleados" => OrdenDelCapitalDeTrabajo[4],
            "isr" or "impuestos" => OrdenDelCapitalDeTrabajo[5],
            _ when r is "115" or "116" or "117" => OrdenDelCapitalDeTrabajo[1],
            _ when r is "109" or "120" or "173" or "175" or "182" => OrdenDelCapitalDeTrabajo[2],
            _ when r is "201" or "202" or "205" or "251" or "252" => OrdenDelCapitalDeTrabajo[3],
            "otros" when r is "107" or "106" => OrdenDelCapitalDeTrabajo[0],
            _ => OrdenDelCapitalDeTrabajo[6],
        };
    }
}
