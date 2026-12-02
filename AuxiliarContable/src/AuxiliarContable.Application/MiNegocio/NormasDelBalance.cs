using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Cómo se encuadra cada cuenta del balance en las NIF (pedido 30-nov-2026): la NIF A es el marco que aplica a todo, la B
/// la estructura (B-6: activo, pasivo y capital a corto y largo plazo), la C la norma de cada concepto donde viven las
/// cuentas, la D los casos que también las afectan (ingresos, beneficios a empleados, impuestos, arrendamientos…) y la E
/// la de su actividad. La norma de cada cuenta sale del código agrupador del SAT (columna NIF del Anexo 24): la primera C
/// es la principal y las demás «también aplican»; por el nombre se agregan D-5 (arrendamiento) y C-13 (partes
/// relacionadas). Las fichas (qué es, reconocimiento, valuación, presentación, revelación, con párrafos) son resúmenes
/// propios del compendio NIF 2026, no su texto.
/// </summary>
public static class NormasDelBalance
{
    private static readonly Lazy<Dictionary<string, FichaNifDto>> Todas = new(Cargar);

    public static IReadOnlyDictionary<string, FichaNifDto> Fichas => Todas.Value;

    public static FichaNifDto? Ficha(string clave) => Todas.Value.GetValueOrDefault(clave);

    /// <summary>«C-3, D-1» y el nombre de la cuenta -> (la norma principal, las que también aplican).</summary>
    public static (string Principal, List<string> Tambien) Encuadrar(string? nifDelCatalogo, string nombre)
    {
        var claves = (nifDelCatalogo ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var n = nombre.ToLowerInvariant();
        if (n.Contains("arrendamiento"))
        {
            claves.Add("D-5");
        }

        if (n.Contains("parte relacionada") || n.Contains("partes relacionadas"))
        {
            claves.Add("C-13");
        }

        claves = claves.Distinct().ToList();
        var principal = claves.FirstOrDefault(c => c.StartsWith("C-", StringComparison.Ordinal)) ?? claves.FirstOrDefault() ?? "";
        return (principal, claves.Where(c => c != principal).ToList());
    }

    /// <summary>
    /// Las NIF de la serie E (y su estructura) que le tocan por su actividad o régimen. <paramref name="acercaDelNegocio"/>:
    /// lo que contó en «Mi negocio»; si ahí dice que es sin fines de lucro, también es B-16 aunque el perfil no lo diga.
    /// </summary>
    public static List<string> PorActividad(string? regimenes, string? actividades, string? giro, string? acercaDelNegocio = null)
    {
        var r = new List<string>();
        var reg = (regimenes ?? "").ToLowerInvariant();
        var act = $"{actividades} {giro}".ToLowerInvariant();
        if (reg.Contains("603") || reg.Contains("no lucrativ") || DiceQueEsNoLucrativa(acercaDelNegocio))
        {
            r.AddRange(["E-2", "B-16"]);
        }

        if (new[] { "agrícol", "agricol", "ganad", "cultivo", "siembra", "avícol", "avicol", "acuícol", "acuicol", "silvícol", "silvicol", "pesca", "agropecuar" }
            .Any(act.Contains))
        {
            r.Add("E-1");
        }

        return r;
    }

    private static readonly string[] SenalesDeNoLucrativa =
    [
        "sin fines de lucro", "sin fin de lucro", "sin animo de lucro", "fines no lucrativos", "no lucrativa", "no lucrativo",
        "donataria", "asociacion civil", "institucion de asistencia privada", "organizacion de la sociedad civil",
    ];

    /// <summary>Si el texto libre del cliente dice que es una entidad sin fines de lucro (sin acentos ni mayúsculas).</summary>
    public static bool DiceQueEsNoLucrativa(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var t = new string(texto.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        t = string.Join(' ', t.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return SenalesDeNoLucrativa.Any(t.Contains);
    }

    /// <summary>Ordena las normas como las lee un contador: C por número, luego D, E y B.</summary>
    public static int Orden(string clave)
    {
        if (clave.Length < 3 || !int.TryParse(clave[2..], out var numero))
        {
            return 9999;
        }

        return clave[0] switch { 'C' => 0, 'D' => 1000, 'E' => 2000, 'B' => 3000, _ => 4000 } + numero;
    }

    private static Dictionary<string, FichaNifDto> Cargar()
    {
        using var s = typeof(NormasDelBalance).Assembly.GetManifestResourceStream("AuxiliarContable.MiNegocio.fichas_nif.json");
        if (s is null)
        {
            return [];
        }

        var lista = JsonSerializer.Deserialize<List<FichaNifDto>>(s, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return lista.Where(f => f.Clave.Length > 0).GroupBy(f => f.Clave).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
    }
}
