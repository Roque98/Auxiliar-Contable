using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Qué tanto se parece el nombre que escribió el cliente («Alcatraces», «harinera del centro») al de una factura
/// («LOS ALCATRACES SA DE CV»): sin acentos, mayúsculas, signos, régimen societario (S.A. de C.V., S. de R.L., S.C.…) ni
/// artículos; cada palabra se compara también con errores de dedo («Alcatrases»). 1 es el mismo nombre.
/// </summary>
public static class ParecidoDeNombres
{
    /// <summary>Desde aquí se propone; desde <see cref="Seguro"/> y sin otro cerca, se da por hecho.</summary>
    public const double Minimo = 0.6;
    public const double Seguro = 0.9;

    private static readonly HashSet<string> Vacias = new(StringComparer.Ordinal)
    {
        "EL", "LA", "LOS", "LAS", "DE", "DEL", "Y", "E", "EN", "THE", "AND", "OF",
        "SA", "CV", "S", "A", "C", "V", "RL", "R", "L", "SAPI", "SAB", "SC", "AC", "SAS", "SPR", "SOFOM", "ENR", "IAP", "ABP",
        "SOCIEDAD", "ANONIMA", "CAPITAL", "VARIABLE", "RESPONSABILIDAD", "LIMITADA", "CIVIL", "ASOCIACION", "COMPANIA", "CIA",
    };

    /// <summary>Las palabras que cuentan del nombre.</summary>
    public static IReadOnlyList<string> Palabras(string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre))
        {
            return [];
        }

        var sb = new StringBuilder();
        foreach (var ch in nombre.Normalize(NormalizationForm.FormD))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : ch is '&' ? ' ' : ' ');
        }

        var palabras = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var utiles = palabras.Where(p => !Vacias.Contains(p)).ToList();
        return utiles.Count > 0 ? utiles : palabras.ToList();
    }

    /// <summary>0 a 1. Pesa más que lo que escribió el cliente esté en el nombre de la factura que al revés.</summary>
    public static double Parecido(string? escrito, string? enLaFactura)
    {
        var q = Palabras(escrito);
        var t = Palabras(enLaFactura);
        if (q.Count == 0 || t.Count == 0)
        {
            return 0;
        }

        if (string.Join(' ', q) == string.Join(' ', t))
        {
            return 1;
        }

        var cubre = q.Average(p => t.Max(x => Palabra(p, x)));
        var cubierto = t.Average(p => q.Max(x => Palabra(x, p)));
        return Math.Round(0.75 * cubre + 0.25 * cubierto, 3);
    }

    /// <summary>Dos palabras: iguales 1; una empieza con la otra (al menos 4 letras) 0.85; con un error de dedo, según distancia.</summary>
    private static double Palabra(string a, string b)
    {
        if (a == b)
        {
            return 1;
        }

        if (Math.Min(a.Length, b.Length) >= 4 && (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)))
        {
            return 0.85;
        }

        var largo = Math.Max(a.Length, b.Length);
        if (largo < 4)
        {
            return 0;
        }

        var parecido = 1 - (double)Distancia(a, b) / largo;
        return parecido >= 0.8 ? parecido : 0;
    }

    private static int Distancia(string a, string b)
    {
        var d = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            d[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            var previo = d[0];
            d[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var temp = d[j];
                d[j] = Math.Min(Math.Min(d[j] + 1, d[j - 1] + 1), previo + (a[i - 1] == b[j - 1] ? 0 : 1));
                previo = temp;
            }
        }

        return d[b.Length];
    }

    public sealed record Candidato(string Rfc, string Nombre, double Parecido);

    /// <summary>Los que se parecen (de más a menos), hasta <paramref name="max"/>.</summary>
    public static List<Candidato> Buscar(string escrito, IEnumerable<(string Rfc, string Nombre)> terceros, int max = 3) =>
        terceros.Select(t => new Candidato(t.Rfc, t.Nombre, Parecido(escrito, t.Nombre)))
            .Where(c => c.Parecido >= Minimo)
            .OrderByDescending(c => c.Parecido).ThenBy(c => c.Nombre, StringComparer.Ordinal)
            .Take(max).ToList();

    /// <summary>¿El primero es claramente él? (muy parecido y sin otro casi igual de parecido).</summary>
    public static bool EsSeguro(IReadOnlyList<Candidato> candidatos) =>
        candidatos.Count > 0 && candidatos[0].Parecido >= Seguro && (candidatos.Count == 1 || candidatos[0].Parecido - candidatos[1].Parecido >= 0.1);
}
