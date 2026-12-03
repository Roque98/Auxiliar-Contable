using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AuxiliarContable.Permisos;

/// <summary>
/// Los permisos y trámites de Morelos por giro y municipio (sin IA): Leyes de Ingresos 2026 de los 36 municipios y
/// leyes estatales, del papel de trabajo del 04-11-2026 (herramientas/permisos/extraer_morelos.py). El giro se adivina
/// por las palabras de la actividad de la constancia (las mismas reglas del papel de trabajo); el despacho lo corrige.
/// </summary>
public static class CatalogoDePermisos
{
    public sealed class Datos
    {
        [JsonPropertyName("fuente")] public string Fuente { get; set; } = "";
        [JsonPropertyName("uma")] public decimal Uma { get; set; }
        [JsonPropertyName("giros")] public List<Giro> Giros { get; set; } = [];
        [JsonPropertyName("estatal")] public List<Estatal> Estatal { get; set; } = [];
        [JsonPropertyName("municipios")] public List<Municipio> Municipios { get; set; } = [];
    }

    public sealed class Giro
    {
        [JsonPropertyName("c")] public string Clave { get; set; } = "";
        [JsonPropertyName("n")] public string Nombre { get; set; } = "";

        /// <summary>obligatoria (el giro ES alcohol), opcional (solo si vende) o no.</summary>
        [JsonPropertyName("alcohol")] public string Alcohol { get; set; } = "no";

        [JsonPropertyName("re")] public string Regex { get; set; } = "";
        [JsonPropertyName("aparte")] public string Aparte { get; set; } = "";
    }

    public sealed class Estatal
    {
        [JsonPropertyName("c")] public string Clave { get; set; } = "";
        [JsonPropertyName("tema")] public string Tema { get; set; } = "";
        [JsonPropertyName("obligacion")] public string Obligacion { get; set; } = "";
        [JsonPropertyName("quien")] public string Quien { get; set; } = "";
        [JsonPropertyName("fundamento")] public string Fundamento { get; set; } = "";
        [JsonPropertyName("cuota")] public string Cuota { get; set; } = "";
        [JsonPropertyName("periodicidad")] public string Periodicidad { get; set; } = "";
        [JsonPropertyName("autoridad")] public string Autoridad { get; set; } = "";

        /// <summary>Claves de giro, o «*» para todos.</summary>
        [JsonPropertyName("giros")] public List<string> Giros { get; set; } = [];
    }

    public sealed class Municipio
    {
        [JsonPropertyName("inegi")] public string Inegi { get; set; } = "";
        [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
        [JsonPropertyName("giros")] public Dictionary<string, Cuotas> Giros { get; set; } = [];
    }

    public sealed class Cuotas
    {
        [JsonPropertyName("funcionamiento")] public Concepto Funcionamiento { get; set; } = new();
        [JsonPropertyName("pc")] public Concepto ProteccionCivil { get; set; } = new();
        [JsonPropertyName("ambiental")] public Concepto Ambiental { get; set; } = new();
        [JsonPropertyName("suelo")] public Concepto UsoDeSuelo { get; set; } = new();
        [JsonPropertyName("sanitario")] public Concepto Sanitario { get; set; } = new();
        [JsonPropertyName("alcohol")] public Alcohol Alcohol { get; set; } = new();
        [JsonPropertyName("aperturaSin")] public decimal? AperturaSin { get; set; }
        [JsonPropertyName("aperturaCon")] public decimal? AperturaCon { get; set; }
        [JsonPropertyName("impactoAmbiental")] public string ImpactoAmbiental { get; set; } = "";
    }

    public sealed class Concepto
    {
        [JsonPropertyName("concepto")] public string Texto { get; set; } = "";
        [JsonPropertyName("uma")] public decimal? Uma { get; set; }
        [JsonPropertyName("min")] public decimal? Min { get; set; }
        [JsonPropertyName("max")] public decimal? Max { get; set; }
        [JsonPropertyName("fundamento")] public string Fundamento { get; set; } = "";

        /// <summary>La ley trae algo para este giro (no «—» ni vacío).</summary>
        public bool Hay => Texto.Length > 0 && Texto != "—";
    }

    public sealed class Alcohol
    {
        [JsonPropertyName("concepto")] public string Texto { get; set; } = "";
        [JsonPropertyName("nuevaMin")] public decimal? NuevaMin { get; set; }
        [JsonPropertyName("nuevaMax")] public decimal? NuevaMax { get; set; }
        [JsonPropertyName("refrendoMin")] public decimal? RefrendoMin { get; set; }
        [JsonPropertyName("refrendoMax")] public decimal? RefrendoMax { get; set; }
        [JsonPropertyName("fundamento")] public string Fundamento { get; set; } = "";
    }

    private static readonly Lazy<Datos> Carga = new(() =>
    {
        using var s = typeof(CatalogoDePermisos).Assembly.GetManifestResourceStream("AuxiliarContable.Permisos.permisos_morelos.json")!;
        return JsonSerializer.Deserialize<Datos>(s)!;
    });

    private static readonly Lazy<List<(Giro Giro, Regex Re)>> Reglas = new(() =>
        Carga.Value.Giros.Where(g => g.Regex.Length > 0)
            .Select(g => (g, new Regex(g.Regex, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2)))).ToList());

    public static Datos Morelos => Carga.Value;

    /// <summary>El giro regulatorio de una actividad (texto de la constancia o título SCIAN); null si no hay texto.</summary>
    public static Giro? GiroDe(string? actividad)
    {
        var t = Normalizar(actividad);
        if (t.Length == 0)
        {
            return null;
        }

        string? clave = Regex.IsMatch(t, "tienda de conveniencia|supermercado|autoservicio|departamental") ? "AUTOSERVICIO"
            : Regex.IsMatch(t, "abarrot|miscelan|minisuper|tendajon") ? "ABARROTES"
            // Nombres del SAT que confunden las reglas: «Salones y clínicas de belleza» no es un hospital.
            : Regex.IsMatch(t, "belleza|peluquer|barberi|estetica|tatuaj") ? "ESTETICA"
            : null;
        clave ??= Reglas.Value.FirstOrDefault(r => Coincide(r.Re, t)).Giro?.Clave;
        clave ??= Regex.IsMatch(t, @"fabricacion|elaboracion|manufactur|industri|maquila") ? "INDUSTRIA"
            : Regex.IsMatch(t, @"contabilidad|auditoria|consultori|asesoria|abogad|juridic|notari|arquitect|ingenieri|diseno|publicidad|profesional|despacho")
                ? "OFICINA"
            : Regex.IsMatch(t, @"comercio|venta|tienda") ? "COMERCIO"
            : "SERVICIO";
        return Morelos.Giros.FirstOrDefault(g => g.Clave == clave);
    }

    /// <summary>Una regla que tarda demasiado (máquina lenta o texto raro) no cuenta, en vez de tirar la consulta.</summary>
    private static bool Coincide(Regex re, string texto)
    {
        try
        {
            return re.IsMatch(texto);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    /// <summary>El municipio de Morelos que menciona un domicilio (el nombre más largo gana: «Emiliano Zapata» antes que «Zapata»).</summary>
    public static Municipio? MunicipioDe(string? domicilio)
    {
        var t = " " + Normalizar(domicilio) + " ";
        if (t.Trim().Length == 0)
        {
            return null;
        }

        return Morelos.Municipios.OrderByDescending(m => m.Nombre.Length)
            .FirstOrDefault(m => t.Contains(" " + Normalizar(m.Nombre) + " ", StringComparison.Ordinal));
    }

    public static Municipio? Buscar(string? municipio) =>
        string.IsNullOrWhiteSpace(municipio) ? null
            : Morelos.Municipios.FirstOrDefault(m => m.Inegi == municipio.Trim() || m.Inegi.EndsWith(municipio.Trim().PadLeft(3, '0'), StringComparison.Ordinal)
                                                     || Normalizar(m.Nombre) == Normalizar(municipio));

    /// <summary>Sin acentos, en minúsculas y con espacios simples (como el papel de trabajo).</summary>
    public static string Normalizar(string? s)
    {
        var sb = new StringBuilder();
        foreach (var ch in (s ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
            }
        }

        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }
}
