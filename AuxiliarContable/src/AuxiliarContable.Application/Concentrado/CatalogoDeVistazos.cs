using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.Concentrado;

/// <summary>
/// Los vistazos que puede elegir el cliente: temas armados por el despacho (cada uno suma ciertas cuentas del código
/// agrupador) y cualquier cuenta o subcuenta del catálogo. No se inventan otros.
/// </summary>
public static class CatalogoDeVistazos
{
    public const string Tienes = "Lo que tienes";
    public const string Debes = "Lo que debes";
    public const string Capital = "Capital";
    public const string Resultados = "Resultados del año";
    public const string Cuentas = "Cuentas del catálogo";

    /// <param name="Prefijos">Cuentas (o rubros) que suma; las que empiezan con «-» restan (p. ej. la depreciación).</param>
    /// <param name="Deudora">Su sentido normal: deudora (lo que tienes, gastos) o acreedora (lo que debes, ingresos).</param>
    /// <param name="DelAnio">Es de resultados: lo acumulado del ejercicio, no un saldo.</param>
    public sealed record Vistazo(string Clave, string Nombre, string Grupo, string Explicacion, string[] Prefijos, bool Deudora, bool DelAnio = false);

    private static Vistazo T(string clave, string nombre, string grupo, string explicacion, bool deudora, params string[] prefijos) =>
        new(clave, nombre, grupo, explicacion, prefijos, deudora, grupo == Resultados);

    public static readonly IReadOnlyList<Vistazo> Temas =
    [
        T("dinero", "Dinero en caja y bancos", Tienes, "Lo que hay en caja y en tus cuentas de banco.", true, "101", "102"),
        T("inversiones", "Inversiones", Tienes, "Inversiones y otros instrumentos financieros.", true, "103", "104"),
        T("clientes", "Clientes que me deben", Tienes, "Lo que tus clientes te deben por facturas a crédito.", true, "105", "106", "-108"),
        T("deudores", "Préstamos que hice (deudores diversos)", Tienes, "Lo que te deben socios, trabajadores u otros.", true, "107"),
        T("impuestos_a_favor", "Impuestos a favor", Tienes, "Saldos a favor de impuestos, subsidios y estímulos por aplicar.", true, "110", "111", "112", "113"),
        T("iva_acreditable", "IVA acreditable", Tienes, "El IVA de tus compras: ya pagado o pendiente de pagar.", true, "118", "119"),
        T("pagos_provisionales", "Pagos provisionales de ISR", Tienes, "Los pagos de ISR del año, que se restan en la anual.", true, "114"),
        T("inventario", "Inventario", Tienes, "La mercancía y materia prima que tienes.", true, "115", "-116", "117"),
        T("anticipos_a_proveedores", "Anticipos a proveedores", Tienes, "Lo que pagaste por adelantado y todavía no te entregan.", true, "120"),
        T("pagos_anticipados", "Pagos anticipados", Tienes, "Seguros, rentas y otros gastos pagados por adelantado.", true, "109", "121", "173", "175", "182"),
        T("activo_fijo", "Mi equipo, mobiliario y vehículos (activo fijo)", Tienes, "Tus bienes del negocio menos su depreciación.", true,
            "151", "152", "153", "154", "155", "156", "157", "158", "159", "160", "161", "162", "163", "164", "165", "166", "167", "168", "169", "170", "-171", "-172"),
        T("intangibles", "Marcas, software y otros intangibles", Tienes, "Lo que pagaste por bienes sin cuerpo, menos su amortización.", true, "174", "176", "177", "178", "179", "180", "181", "-183"),
        T("depositos", "Depósitos en garantía", Tienes, "Depósitos que te deben regresar.", true, "184"),
        T("proveedores", "Proveedores por pagar", Debes, "Lo que debes por mercancía y materia prima.", false, "201", "202"),
        T("acreedores", "Acreedores diversos", Debes, "Lo que debes por gastos, servicios e inversiones, y a otras personas.", false, "205", "251"),
        T("prestamos", "Préstamos y créditos", Debes, "Préstamos de bancos y otros, a corto y largo plazo.", false, "204", "252", "254"),
        T("anticipos_de_clientes", "Anticipos de clientes", Debes, "Lo que te pagaron por adelantado y todavía no entregas.", false, "203", "206", "253"),
        T("iva_trasladado", "IVA trasladado", Debes, "El IVA de tus ventas: cobrado y por cobrar.", false, "207", "208", "209"),
        T("retenciones", "Impuestos retenidos por enterar", Debes, "Lo que retuviste (sueldos, honorarios, rentas…) y tienes que pagar al SAT.", false, "216"),
        T("impuestos_por_pagar", "Impuestos y derechos por pagar", Debes, "Impuestos propios pendientes de pagar.", false, "213", "212"),
        T("nomina_por_pagar", "Sueldos y cuotas por pagar", Debes, "Sueldos, aguinaldos y cuotas del IMSS e INFONAVIT pendientes.", false, "210", "211"),
        T("ptu", "PTU por pagar", Debes, "La participación de los trabajadores en las utilidades.", false, "215"),
        T("capital_social", "Capital social y aportaciones", Capital, "Lo que aportaron los socios o el dueño.", false, "301", "302", "303", "306"),
        T("utilidades_anteriores", "Utilidades de años anteriores", Capital, "Lo que se ganó (o perdió) en años pasados.", false, "304"),
        T("ventas", "Ventas del año", Resultados, "Lo que vendiste en el año, menos devoluciones y descuentos.", false, "401", "402"),
        T("otros_ingresos", "Otros ingresos del año", Resultados, "Ingresos que no son de tu venta normal.", false, "403", "703", "704"),
        T("costo_de_ventas", "Costo de lo vendido en el año", Resultados, "Lo que te costó lo que vendiste.", true, "501", "502", "503", "504", "505"),
        T("gastos", "Gastos del año", Resultados, "Lo que cuesta operar: administración, venta y generales.", true, "601", "602", "603", "604", "605", "606", "607", "610", "612", "613", "614"),
        T("gastos_financieros", "Comisiones e intereses bancarios del año", Resultados, "Lo que te cobran bancos y financieras.", true, "701"),
    ];

    private static readonly Dictionary<string, Vistazo> PorClave = Temas.ToDictionary(t => t.Clave, StringComparer.Ordinal);

    /// <summary>Los que salen si el cliente todavía no elige los suyos.</summary>
    public static readonly IReadOnlyList<string> PorOmision = ["dinero", "clientes", "proveedores", "retenciones", "ventas", "gastos"];

    /// <summary>Un tema o una cuenta del catálogo («cuenta:102», «cuenta:102.01»); null si no existe.</summary>
    public static Vistazo? Buscar(string clave)
    {
        if (PorClave.TryGetValue(clave, out var t))
        {
            return t;
        }

        if (!clave.StartsWith("cuenta:", StringComparison.Ordinal) || HojaContable.DelCatalogo(clave[7..]) is not { } c || c.Codigo[0] is < '1' or > '7')
        {
            return null;
        }

        var resultados = c.Codigo[0] >= '4';
        return new Vistazo(clave, $"{c.Codigo} · {c.Nombre}", resultados ? Resultados : c.Codigo[0] switch { '1' => Tienes, '2' => Debes, _ => Capital },
            c.Seccion, [c.Codigo], c.Naturaleza == "D", resultados);
    }

    /// <summary>Todas las cuentas y subcuentas del catálogo (para elegir una en específico), por sección.</summary>
    public static IEnumerable<Vistazo> DeCuentas() =>
        HojaContable.CuentasDelCatalogo().Where(c => c.Codigo[0] is >= '1' and <= '7').Select(c => Buscar("cuenta:" + c.Codigo)!);
}
