using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AuxiliarContable.Normativa.Dof;

public record ClasificacionDelDof(string Materia, string Accion, int Relevancia, IReadOnlyList<string> Leyes, string Motivo);

/// <summary>
/// Reglas fijas (sin IA) para decidir de qué trata cada nota del DOF y si le importa al despacho. Las claves son las de la
/// biblioteca de leyes (RAG). Mejor marcar de más: lo dudoso queda como «contexto» (1) y no se pierde.
/// </summary>
public static class ClasificadorDelDof
{
    /// <summary>Las del núcleo fiscal: cualquier cosa que las toque es relevancia 3.</summary>
    public static readonly HashSet<string> Nucleo = ["CFF", "LISR", "LIVA", "LIEPS", "LIF", "RMF", "LFD", "RCFF", "RLISR", "RLIVA"];

    private static readonly (Regex Patron, string Clave)[] LeyesConocidas =
    [
        (R(@"codigo fiscal de la federacion"), "CFF"),
        (R(@"reglamento del codigo fiscal"), "RCFF"),
        (R(@"reglamento de la ley del impuesto sobre la renta"), "RLISR"),
        (R(@"reglamento de la ley del impuesto al valor agregado"), "RLIVA"),
        (R(@"impuesto sobre la renta"), "LISR"),
        (R(@"impuesto al valor agregado"), "LIVA"),
        (R(@"impuesto especial sobre produccion y servicios|\bieps\b"), "LIEPS"),
        (R(@"ley de ingresos de la federacion"), "LIF"),
        (R(@"miscelanea fiscal"), "RMF"),
        (R(@"ley federal de derechos"), "LFD"),
        (R(@"comercio exterior"), "RGCE"),
        (R(@"ley aduanera"), "LAdua"),
        (R(@"impuestos generales de importacion"), "LIGIE"),
        (R(@"ley federal del trabajo|plataformas digitales"), "LFT"),
        (R(@"seguro social|\bimss\b"), "LSS"),
        (R(@"fondo nacional de la vivienda|infonavit"), "LIFNVT"),
        (R(@"fondo nacional para el consumo|fonacot"), "LIFNCT"),
        (R(@"sistemas? de ahorro para el retiro"), "LSAR"),
        (R(@"servicios especializados|obras especializadas"), "REPSE"),
        (R(@"salarios? minimos?"), "SALARIOS-MINIMOS"),
        (R(@"participacion de los trabajadores en las utilidades"), "PTU"),
        (R(@"unidad de medida y actualizacion"), "UMA"),
        (R(@"indice nacional de precios"), "INPC"),
        (R(@"recursos de procedencia ilicita|operaciones relevantes|operaciones inusuales"), "LFPIORPI"),
        (R(@"instituciones de seguros|contrato de seguro"), "LISF"),
        (R(@"sociedades mercantiles"), "LGSM"),
        (R(@"titulos y operaciones de credito"), "LGTOC"),
        (R(@"codigo de comercio"), "CCom"),
        (R(@"procedimiento contencioso administrativo"), "LFPCA"),
        (R(@"coordinacion fiscal"), "LCF"),
        (R(@"firma electronica avanzada"), "LFEA"),
        (R(@"estimulos? fiscal|beneficios fiscales|region fronteriza|frontera norte|frontera sur"), "DECRETO-ESTIMULOS"),
        (R(@"tipo de cambio"), "TIPO-DE-CAMBIO"),
        (R(@"tasas? de interes interbancaria"), "TIIE"),
        (R(@"tasa de recargos|recargos"), "RECARGOS"),
    ];

    private static readonly Regex Fiscal = R(@"fiscal|impuesto|contribu|tributari|miscelanea|factura|comprobante|deduc|estimulo|aduan|derechos");
    private static readonly Regex Laboral = R(@"trabaj|salari|seguro social|vivienda|fonacot|retiro|imss|infonavit|sindical|previsi");
    private static readonly Regex Financiero = R(@"instituciones de credito|emisoras de valores|mercado de valores|almacenes generales|sociedades financieras|casas de bolsa|fondos de inversion|operaciones relevantes|operaciones inusuales|oficial de cumplimiento");
    private static readonly Regex Ruido = R(@"^aviso ref:|- ref:\d|licitacion|convocatoria|asociacion religiosa|codigo de conducta|reglas de operacion del programa|calendario de presupuesto|premio nacional|ocupacion temporal|salida de los limites|salida del territorio|ascensos y recompensas|sentencia dictada|edicto|norma oficial mexicana|nom-\d");

    public static ClasificacionDelDof Clasificar(string? organismo, string? titulo)
    {
        var org = Plano(organismo);
        var t = Plano(titulo);
        if (t.Length == 0 || Ruido.IsMatch(t))
        {
            return new ClasificacionDelDof("otro", "aviso", 0, [], "Licitación, edicto, convocatoria o aviso sin relación con la normativa del despacho.");
        }

        var leyes = LeyesConocidas.Where(l => l.Patron.IsMatch(t)).Select(l => l.Clave).Distinct().ToList();
        // «Ley del Impuesto sobre la Renta» dentro de su reglamento: no la cuentes dos veces.
        if (leyes.Contains("RLISR")) leyes.Remove("LISR");
        if (leyes.Contains("RLIVA")) leyes.Remove("LIVA");
        if (leyes.Contains("RCFF")) leyes.Remove("CFF");

        var accion = Accion(t);
        var hacienda = org.Contains("hacienda") || org.Contains("administracion tributaria");
        var materia =
            leyes.Any(Nucleo.Contains) || (hacienda && Fiscal.IsMatch(t)) || leyes.Contains("DECRETO-ESTIMULOS") || leyes.Contains("RECARGOS") ? "fiscal"
            : leyes.Contains("RGCE") || leyes.Contains("LAdua") || leyes.Contains("LIGIE") ? "comercio exterior"
            : Laboral.IsMatch(t) || org.Contains("trabajo y prevision") || org.Contains("seguro social") || org.Contains("vivienda para los trabajadores") ? "laboral y seguridad social"
            : Financiero.IsMatch(t) ? "financiero"
            : leyes.Contains("INPC") || leyes.Contains("UMA") || leyes.Contains("TIPO-DE-CAMBIO") || leyes.Contains("TIIE") ? "indicadores"
            : "otras leyes";

        int relevancia;
        string motivo;
        if (leyes.Any(Nucleo.Contains) || materia == "fiscal")
        {
            relevancia = 3;
            motivo = "Toca el núcleo fiscal: revisar la biblioteca y lo que se calcula con ella.";
        }
        else if (leyes.Count > 0 && !leyes.All(l => l is "TIPO-DE-CAMBIO" or "TIIE"))
        {
            relevancia = 2;
            motivo = $"Mueve normativa que usamos ({string.Join(", ", leyes)}).";
        }
        else if (materia is "laboral y seguridad social" or "comercio exterior" or "financiero" or "indicadores"
                 || (accion is "reforma" or "expide" or "abroga" && t.Contains("ley")))
        {
            relevancia = 1;
            motivo = materia == "indicadores" ? "Indicador del día (tipo de cambio o tasas)." : "Puede afectar a algún cliente según su giro.";
        }
        else
        {
            relevancia = 0;
            motivo = "No toca la normativa del despacho.";
        }

        return new ClasificacionDelDof(materia, accion, relevancia, leyes, motivo);
    }

    private static string Accion(string t) =>
        t.Contains("abroga") ? "abroga"
        : Regex.IsMatch(t, @"\bse expide|por el que se expide|se emite|se emiten|se dan a conocer las (reglas|disposiciones)") ? "expide"
        : Regex.IsMatch(t, @"reforma|adiciona|deroga|modifica") ? "reforma"
        : t.StartsWith("anexo") || t.Contains(" anexo") ? "anexo"
        : t.Contains("resolucion miscelanea") || t.Contains("reglas generales") || t.Contains("reglas de caracter general") ? "reglas"
        : Regex.IsMatch(t, @"tipo de cambio|tasa|indice nacional|valor de la unidad") ? "indicador"
        : t.StartsWith("decreto") ? "decreto"
        : "aviso";

    private static Regex R(string p) => new(p, RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Minúsculas y sin acentos, para comparar como lo escriba el DOF.</summary>
    public static string Plano(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var d = s.Normalize(NormalizationForm.FormD);
        var b = new StringBuilder(d.Length);
        foreach (var c in d)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c));
        }

        return Regex.Replace(b.ToString(), @"\s+", " ").Trim();
    }
}
