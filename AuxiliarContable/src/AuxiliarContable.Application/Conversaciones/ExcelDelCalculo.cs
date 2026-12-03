using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using AuxiliarContable.IA;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// Un cálculo se entrega con su Excel formulado (pedido del despacho, 30-nov-2026): la instrucción sola no bastaba, desde
/// que existe generar_archivo con «calculo» el asistente no lo usó ni una vez y la persona se quedaba con la copia de la
/// tabla en puras cantidades. Si la respuesta trae un cálculo y en el turno no se armó ese Excel, se le pide una vez.
/// </summary>
public static class ExcelDelCalculo
{
    // Encabezado de una tabla de cálculo: «| Concepto | Operación | Importe |».
    private static readonly Regex EncabezadoDeCalculo = new(@"(?i)\b(operaci[oó]n|c[aá]lculo|f[oó]rmula|procedimiento)\b",
        RegexOptions.CultureInvariant);

    // Una cuenta dentro de una celda: «320.21 × 30», «9,606.30 − 7,168.52», «2,437.78 * 10.88 %», «3,400 ÷ 7». El signo va con
    // espacios: «61×61» o «1.22×2.44» son MEDIDAS de un producto, no cuentas (3-dic-2026: una tabla de claves SAT de plafón y
    // tablaroca se tomó por cálculo y el asistente armó un Excel inventado con el ejemplo de sus instrucciones).
    private static readonly Regex Cuenta = new(@"\d[\d,]*(\.\d+)?\s*%?\s+(×|÷|−|\*|[+\-/x])\s+\$?\d",
        RegexOptions.CultureInvariant);

    // Medidas: «61 x 61 cm», «1.22 × 2.44 m», «2 x 4 pulgadas».
    private static readonly Regex Medida = new(@"\d\s*[x×]\s*\d[\d.,]*\s*(cm|mm|m|mts|metros|in|pulg\w*|"")(\W|$)",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public const string Aviso =
        "Tu respuesta trae un cálculo y todavía no armaste su Excel con fórmulas. Llama ahora generar_archivo con formato " +
        "«excel» y «calculo»: el mismo desglose paso a paso (hoja «Datos» con los supuestos en amarillo, una hoja por " +
        "cálculo, las tablas que usaste) y que los resultados coincidan con los que diste. Si lo regresa con error, " +
        "corrígelo. Usa SOLO las cifras de tu respuesta de este turno, NUNCA los ejemplos de tus instrucciones. Después " +
        "contesta SOLO una línea: «Te dejé abajo el Excel con fórmulas: si cambias los datos amarillos, todo se " +
        "recalcula.». No repitas la respuesta. Si tu respuesta en realidad NO trae un cálculo con importes (p. ej. es una " +
        "tabla de claves, medidas o datos), no armes nada y contesta exactamente: " + SinCalculo;

    /// <summary>Lo que contesta el modelo cuando el aviso fue un falso positivo: no se le enseña a la persona.</summary>
    public const string SinCalculo = "SIN_CALCULO";

    /// <summary>¿La respuesta es un cálculo de varios pasos? Una tabla con columna de operación o con dos cuentas o más.</summary>
    public static bool EsCalculo(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var tabla = texto.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith('|')).ToList();
        if (tabla.Count < 3)
        {
            return false;
        }

        var encabezados = tabla.Where((l, i) => i + 1 < tabla.Count && Regex.IsMatch(tabla[i + 1], @"^\|[\s:\-|]+\|?$"));
        if (encabezados.Any(l => EncabezadoDeCalculo.IsMatch(l)))
        {
            return true;
        }

        return tabla.SelectMany(l => l.Split('|')).Count(c => Cuenta.IsMatch(c) && !Medida.IsMatch(c)) >= 2;
    }

    /// <summary>¿Este uso armó un Excel con «calculo»?</summary>
    public static bool EsExcelConCalculo(BloqueDeUsoDeHerramienta b) =>
        b.Nombre == HerramientasDelAsistente.GenerarArchivo
        && b.Entrada.ValueKind == JsonValueKind.Object
        && b.Entrada.TryGetProperty("calculo", out var c) && c.ValueKind == JsonValueKind.Object
        && Exportaciones.ArchivoDesdeTexto.Formato(b.Entrada.TryGetProperty("formato", out var x) && x.ValueKind == JsonValueKind.String
            ? x.GetString() : null) == Exportaciones.FormatoDeArchivo.Excel;

    /// <summary>¿Hay que pedirle el Excel? Es un cálculo y en el turno no se armó (ni salió con error).</summary>
    public static bool Falta(string? texto, IEnumerable<BloqueDeUsoDeHerramienta> usosDelTurno) =>
        EsCalculo(texto) && !usosDelTurno.Any(EsExcelConCalculo);
}
