using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AuxiliarContable.Concentrado;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los temas de los que el cliente puede platicar en «Mi negocio»: los recomendados (con su pregunta y su botón),
/// clasificados por estado financiero, y todas las cuentas de primer nivel del código agrupador del SAT para lo que no
/// esté en los recomendados. Más «nuevo», con el título que el cliente le ponga.
/// </summary>
public static class TemasDelNegocio
{
    public const string Situacion = "Estado de situación financiera";
    public const string Resultado = "Estado de resultado integral";
    public const string DelCatalogo = "Más cuentas del catálogo";

    public sealed record Tema(string Clave, string Nombre, string Estado, string Seccion, string Pregunta, string Agregar, bool ConRfc, string? Cuenta);

    private static Tema T(string clave, string nombre, string estado, string seccion, string pregunta, string agregar, bool rfc, string? cuenta) =>
        new(clave, nombre, estado, seccion, pregunta, agregar, rfc, cuenta);

    /// <summary>Los recomendados, en el orden en que se muestran.</summary>
    public static readonly IReadOnlyList<Tema> Recomendados =
    [
        T("bancos", "Bancos", Situacion, "Activo", "¿En qué bancos tienes cuenta y para qué usas cada una (cobrar, pagar, nómina)? Sin números de cuenta ni CLABE.", "Agregar banco", false, "102"),
        T("efectivo", "Caja y efectivo", Situacion, "Activo", "¿Manejas efectivo? ¿Quién lo guarda y cada cuándo lo depositas?", "Agregar caja", false, "101"),
        T("clientes", "Clientes", Situacion, "Activo", "¿Quiénes son tus clientes más frecuentes, qué te compran y cómo te pagan (contado, crédito, días)?", "Agregar cliente", true, "105"),
        T("deudores", "Deudores diversos", Situacion, "Activo", "¿Le prestaste dinero a alguien (socio, trabajador, otra empresa)? ¿Cuánto y cuándo te lo regresa?", "Agregar deudor", true, "107"),
        T("anticipos_a_proveedores", "Anticipos a proveedores", Situacion, "Activo", "¿Pagas por adelantado a algún proveedor? ¿Cuándo te entrega?", "Agregar anticipo", true, "120"),
        T("inventarios", "Inventarios", Situacion, "Activo", "¿Qué mercancía o materia prima tienes, dónde la guardas y cada cuándo la cuentas?", "Agregar inventario", false, "115"),
        T("impuestos_a_favor", "Impuestos a favor", Situacion, "Activo", "¿Tienes saldos a favor de IVA o ISR? ¿Los compensas o pediste devolución?", "Agregar saldo a favor", false, "113"),
        T("activo_fijo", "Maquinaria, mobiliario y equipo", Situacion, "Activo", "¿Qué maquinaria, muebles o equipo usa el negocio? ¿Cuándo los compraste y si tienen factura?", "Agregar equipo", false, "153"),
        T("vehiculos", "Vehículos", Situacion, "Activo", "¿Qué vehículos usa el negocio, a nombre de quién están y para qué se usan?", "Agregar vehículo", false, "154"),
        T("inmuebles", "Terrenos y edificios", Situacion, "Activo", "¿El negocio es dueño de algún terreno, local o bodega?", "Agregar inmueble", false, "152"),
        T("equipo_de_computo", "Equipo de cómputo", Situacion, "Activo", "¿Qué computadoras, terminales o celulares usa el negocio?", "Agregar equipo de cómputo", false, "156"),
        T("intangibles", "Marcas, software y licencias", Situacion, "Activo", "¿Tienes marcas registradas, software o licencias que pagaste?", "Agregar intangible", false, "176"),
        T("depositos_en_garantia", "Depósitos en garantía", Situacion, "Activo", "¿Dejaste depósitos (renta, luz, proveedores) que te deben regresar?", "Agregar depósito", false, "184"),
        T("inversiones", "Inversiones", Situacion, "Activo", "¿Tienes inversiones, pagarés o acciones a nombre del negocio?", "Agregar inversión", false, "103"),
        T("proveedores", "Proveedores", Situacion, "Pasivo", "¿Quiénes son tus proveedores más frecuentes, qué les compras y cómo les pagas (contado, crédito, días)?", "Agregar proveedor", true, "201"),
        T("acreedores", "Acreedores diversos", Situacion, "Pasivo", "¿A quién le debes que no sea proveedor (personas, otras empresas)? ¿Cuánto y cómo le pagas?", "Agregar acreedor", true, "205"),
        T("prestamos", "Préstamos y créditos", Situacion, "Pasivo", "¿Tienes préstamos o créditos (banco, financiera, familiares)? ¿Plazo, pago mensual e intereses?", "Agregar préstamo", true, "204"),
        T("tarjetas", "Tarjetas de crédito", Situacion, "Pasivo", "¿Usas tarjetas de crédito para el negocio? ¿De qué banco y qué pagas con ellas? Sin números de tarjeta.", "Agregar tarjeta", false, "205"),
        T("prestamos_de_socios", "Préstamos de socios", Situacion, "Pasivo", "¿Algún socio o el dueño le prestó dinero al negocio? ¿Se le va a regresar?", "Agregar préstamo de socio", true, "205"),
        T("anticipos_de_clientes", "Anticipos de clientes", Situacion, "Pasivo", "¿Te pagan por adelantado? ¿Cuándo entregas?", "Agregar anticipo de cliente", true, "206"),
        T("impuestos_por_pagar", "Impuestos pendientes", Situacion, "Pasivo", "¿Debes impuestos atrasados o tienes un convenio de pagos con el SAT, el IMSS o el estado?", "Agregar adeudo", false, "213"),
        T("nomina_por_pagar", "Sueldos y cuotas por pagar", Situacion, "Pasivo", "¿Hay sueldos, aguinaldos, cuotas del IMSS o INFONAVIT pendientes de pagar?", "Agregar pendiente", false, "210"),
        T("arrendamiento_financiero", "Arrendamiento financiero", Situacion, "Pasivo", "¿Tienes algo en arrendamiento financiero o leasing (autos, equipo)?", "Agregar arrendamiento", true, "254"),
        T("socios", "Socios y aportaciones", Situacion, "Capital", "¿Quiénes son los socios o dueños y cuánto aportó cada uno?", "Agregar socio", true, "301"),
        T("retiros", "Retiros del dueño y dividendos", Situacion, "Capital", "¿El dueño o los socios sacan dinero del negocio? ¿Cada cuándo y cómo?", "Agregar retiro", false, "306"),
        T("ventas", "Lo que vendes", Resultado, "Ingresos", "¿Qué vendes o qué servicios das, en dónde (local, en línea, plataformas) y cómo cobras?", "Agregar producto o servicio", false, "401"),
        T("otros_ingresos", "Otros ingresos", Resultado, "Ingresos", "¿Recibes otros ingresos (intereses, rentas que cobras, apoyos, venta de equipo usado)?", "Agregar otro ingreso", false, "403"),
        T("rentas", "Rentas que pagas", Resultado, "Costos y gastos", "¿Qué locales, bodegas u oficinas rentas, a quién y si te dan factura?", "Agregar renta", true, "603"),
        T("empleados", "Trabajadores y nómina", Resultado, "Costos y gastos", "¿Cuántas personas trabajan contigo, en qué puestos y cómo se les paga?", "Agregar puesto", false, "601"),
        T("servicios", "Luz, agua, teléfono e internet", Resultado, "Costos y gastos", "¿Qué servicios pagas y a nombre de quién vienen los recibos?", "Agregar servicio", false, "601"),
        T("honorarios", "Honorarios de profesionistas", Resultado, "Costos y gastos", "¿Contratas contador, abogado u otros profesionistas? ¿Te facturan?", "Agregar profesionista", true, "601"),
        T("fletes", "Fletes y envíos", Resultado, "Costos y gastos", "¿Cómo mandas o recibes la mercancía (paqueterías, fleteros)?", "Agregar flete", true, "601"),
        T("combustibles", "Combustibles", Resultado, "Costos y gastos", "¿Cargas gasolina o diésel para el negocio? ¿Cómo la pagas (tarjeta, monedero, efectivo)?", "Agregar combustible", false, "601"),
        T("mantenimiento", "Mantenimiento y reparaciones", Resultado, "Costos y gastos", "¿Qué le das mantenimiento (local, vehículos, maquinaria) y quién lo hace?", "Agregar mantenimiento", true, "601"),
        T("publicidad", "Publicidad", Resultado, "Costos y gastos", "¿Pagas publicidad (redes sociales, volantes, anuncios)? ¿Te dan factura?", "Agregar publicidad", false, "601"),
        T("seguros", "Seguros y fianzas", Resultado, "Costos y gastos", "¿Qué seguros o fianzas tienes (local, autos, mercancía, gastos médicos)?", "Agregar seguro", false, "601"),
        T("comisiones", "Comisiones bancarias y de plataformas", Resultado, "Costos y gastos", "¿Te cobran comisiones la terminal, el banco o las plataformas de venta?", "Agregar comisión", false, "701"),
        T("viaticos", "Viajes y viáticos", Resultado, "Costos y gastos", "¿Viajas por el negocio? ¿Para qué y cada cuándo?", "Agregar viaje", false, "601"),
        T("gastos_personales", "Gastos personales en la cuenta del negocio", Resultado, "Costos y gastos", "¿Pagas cosas personales desde la cuenta del negocio? Cuéntanos cuáles, para separarlas.", "Agregar gasto personal", false, null),
    ];

    private static readonly Dictionary<string, Tema> PorClave = Recomendados.ToDictionary(t => t.Clave, StringComparer.Ordinal);

    /// <summary>Lo que no está en los recomendados: todas las cuentas de primer nivel (101 a 799).</summary>
    public static IEnumerable<Tema> DelCodigoAgrupador() =>
        HojaContable.RubrosDelCatalogo().Where(c => c.Codigo.Length == 3 && c.Codigo[0] is >= '1' and <= '7')
            .Select(c => T("cuenta:" + c.Codigo, $"{c.Codigo} · {c.Nombre}", DelCatalogo, c.Seccion,
                "¿Qué tienes o qué pasa en tu negocio con esta cuenta? Cuéntalo con tus palabras.", "Agregar", false, c.Codigo));

    /// <summary>El tema de una clave, o null si no existe («nuevo» lo resuelve quien llama).</summary>
    public static Tema? Buscar(string clave)
    {
        if (PorClave.TryGetValue(clave, out var t))
        {
            return t;
        }

        if (clave.StartsWith("cuenta:", StringComparison.Ordinal) && HojaContable.DelCatalogo(clave[7..]) is { } c && !c.Codigo.Contains('.'))
        {
            return T(clave, $"{c.Codigo} · {c.Nombre}", DelCatalogo, c.Seccion, "", "Agregar", false, c.Codigo);
        }

        return null;
    }

    public static string NombreDe(string clave) => clave == LoQueCuenta.TemaNuevo ? "Nuevo" : Buscar(clave)?.Nombre ?? clave;

    /// <summary>
    /// Lo que el cliente contó, como texto para el asistente: por tema, cada cosa con su título y lo que dijo, y en lo
    /// nuevo la revisión. Se corta en <paramref name="max"/> caracteres.
    /// </summary>
    public static string Memoria(IEnumerable<LoQueCuenta> cosas, int max = 12000, IReadOnlyDictionary<Guid, string>? enFacturas = null)
    {
        var sb = new StringBuilder();
        foreach (var g in cosas.GroupBy(c => c.Tema).OrderBy(g => g.Key == LoQueCuenta.TemaNuevo).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.Append("## ").Append(NombreDe(g.Key)).Append('\n');
            foreach (var c in g.OrderBy(c => c.Titulo, StringComparer.CurrentCulture))
            {
                sb.Append("- ").Append(c.Titulo);
                if (enFacturas?.GetValueOrDefault(c.Id) is { } ef)
                {
                    sb.Append(" (en sus facturas: ").Append(ef).Append(')');
                }
                else if (c.Rfc is { Length: > 0 })
                {
                    sb.Append(" (RFC ").Append(c.Rfc).Append(')');
                }

                if (c.Texto.Length > 0)
                {
                    sb.Append(": ").Append(c.Texto.ReplaceLineEndings(" "));
                }

                if (c.Revision is { Length: > 0 })
                {
                    sb.Append(" [Revisión: ").Append(c.Clasificacion is { Length: > 0 } cl ? cl + ". " : "").Append(c.Revision.ReplaceLineEndings(" ")).Append(']');
                }

                sb.Append('\n');
                if (sb.Length > max)
                {
                    return sb.ToString(0, max) + " […]";
                }
            }
        }

        return sb.ToString();
    }
}
