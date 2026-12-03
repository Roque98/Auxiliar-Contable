using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Traduce las actividades económicas de la constancia de situación fiscal a la clase SCIAN 2023 de INEGI (sin IA). Los
/// nombres del SAT salen del SCIAN, así que casi siempre coinciden palabra por palabra; cuando no, gana la clase con más
/// palabras en común. Con la clase se compara al negocio contra los Censos Económicos y se sabe qué giro es de verdad.
/// </summary>
public static class ClasificadorScian
{
    /// <summary>Por debajo de esta similitud no se sugiere clase (p. ej. «Asalariado» o «Socio o accionista»).</summary>
    public const double SimilitudMinima = 0.5;

    public sealed record Clase(string Codigo, string Titulo);

    public sealed record Sugerencia(string Actividad, string Codigo, string Titulo, double Similitud, int? Porcentaje);

    private static readonly HashSet<string> Vacias = ["de", "del", "la", "las", "el", "los", "en", "y", "e", "o", "u", "a", "al", "por", "para", "con", "sin", "su", "sus", "que"];

    private static readonly Lazy<List<(Clase Clase, HashSet<string> Palabras, string Normal)>> Catalogo = new(() =>
    {
        using var s = typeof(ClasificadorScian).Assembly.GetManifestResourceStream("AuxiliarContable.MiNegocio.scian_2023_clases.json")!;
        using var doc = JsonDocument.Parse(s);
        return doc.RootElement.GetProperty("clases").EnumerateArray()
            .Select(e => new Clase(e.GetProperty("c").GetString()!, e.GetProperty("t").GetString()!))
            .Select(c => (c, Palabras(c.Titulo), Normalizar(c.Titulo))).ToList();
    });

    public static IReadOnlyList<Clase> Clases => Catalogo.Value.Select(c => c.Clase).ToList();

    /// <summary>Las actividades como las guarda el perfil: lista JSON, una por renglón o separadas por «;».</summary>
    public static List<string> Actividades(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return [];
        }

        var t = texto.Trim();
        if (t.StartsWith('['))
        {
            try
            {
                return JsonSerializer.Deserialize<List<string>>(t)?.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).ToList() ?? [];
            }
            catch (JsonException)
            {
                // no era JSON: se parte como texto
            }
        }

        return t.Split(['\n', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    /// <summary>La clase SCIAN de cada actividad (las que se reconocen), de la de mayor porcentaje a la de menor.</summary>
    public static List<Sugerencia> Sugerir(IEnumerable<string> actividades)
    {
        var res = new List<Sugerencia>();
        foreach (var a in actividades)
        {
            var porcentaje = Regex.Match(a, @"(\d{1,3})\s*%") is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : (int?)null;
            var limpia = Regex.Replace(a, @"^\s*\d+\s*[.)-]?\s+|\(?\s*\d{1,3}\s*%\s*\)?|\d{2}/\d{2}/\d{4}", " ").Trim(' ', '-', ',', '.');
            if (Mejor(limpia) is { } s)
            {
                res.Add(s with { Actividad = limpia, Porcentaje = porcentaje });
            }
        }

        return res.OrderByDescending(s => s.Porcentaje ?? 0).ToList();
    }

    /// <summary>La clase más parecida a una actividad, o null si ninguna llega a <see cref="SimilitudMinima"/>.</summary>
    public static Sugerencia? Mejor(string actividad)
    {
        var normal = Normalizar(actividad);
        var palabras = Palabras(actividad);
        if (palabras.Count == 0)
        {
            return null;
        }

        (Clase Clase, double Sim)? mejor = null;
        foreach (var (clase, p, n) in Catalogo.Value)
        {
            var sim = n == normal ? 1.0 : 2.0 * p.Count(palabras.Contains) / (p.Count + palabras.Count);
            if (mejor is null || sim > mejor.Value.Sim)
            {
                mejor = (clase, sim);
            }
        }

        return mejor is { } x && x.Sim >= SimilitudMinima
            ? new Sugerencia(actividad, x.Clase.Codigo, x.Clase.Titulo, Math.Round(x.Sim, 2), null)
            : null;
    }

    private static string Normalizar(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }

        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static HashSet<string> Palabras(string s) =>
        Normalizar(s).Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(p => !Vacias.Contains(p) && !p.All(char.IsDigit)).Select(Raiz).ToHashSet();

    /// <summary>Quita el plural para que «tienda» y «tiendas» cuenten igual.</summary>
    private static string Raiz(string p) => p.Length > 4 && p.EndsWith("es", StringComparison.Ordinal) ? p[..^2] : p.Length > 3 && p.EndsWith('s') ? p[..^1] : p;
}
