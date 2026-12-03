using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AuxiliarContable.Permisos;

/// <summary>
/// El calendario de permisos (sin IA): qué tiene registrado el negocio, cuándo vence cada cosa y qué avisar. Avisos a
/// <see cref="DiasPrimerAviso"/> y <see cref="DiasSegundoAviso"/> días; el 1 de enero, los refrendos del primer bimestre;
/// una multa o un sello abre <see cref="DiasParaRecurso"/> días para el recurso de reconsideración (LEPC Morelos art. 211).
/// </summary>
public static class CalendarioDePermisos
{
    public const int DiasPrimerAviso = 60;
    public const int DiasSegundoAviso = 30;
    public const int DiasParaRecurso = 15;
    public const string Multa = "MULTA";

    public const string Vencido = "vencido";
    public const string PorVencer = "por_vencer";
    public const string Vigente = "vigente";
    public const string SinFecha = "sin_fecha";

    public sealed class Expediente
    {
        [JsonPropertyName("giro")] public string? Giro { get; set; }
        [JsonPropertyName("municipio")] public string? Municipio { get; set; }
        [JsonPropertyName("registros")] public List<Registro> Registros { get; set; } = [];
    }

    public sealed class Registro
    {
        [JsonPropertyName("id")] public string Id { get; set; } = "";

        /// <summary>M-FUNC, M-PC, E12… del catálogo, o MULTA (multa o sello).</summary>
        [JsonPropertyName("clave")] public string Clave { get; set; } = "";

        [JsonPropertyName("nombre")] public string Nombre { get; set; } = "";
        [JsonPropertyName("folio")] public string? Folio { get; set; }
        [JsonPropertyName("emitido")] public DateOnly? Emitido { get; set; }

        /// <summary>Hasta cuándo vale; en una multa, la fecha en que se notificó.</summary>
        [JsonPropertyName("vence")] public DateOnly? Vence { get; set; }

        [JsonPropertyName("documentoId")] public Guid? DocumentoId { get; set; }

        /// <summary>cliente o despacho.</summary>
        [JsonPropertyName("capturadoPor")] public string CapturadoPor { get; set; } = "";

        [JsonPropertyName("confirmado")] public bool Confirmado { get; set; }
        [JsonPropertyName("confirmadoUtc")] public DateTime? ConfirmadoUtc { get; set; }
        [JsonPropertyName("nota")] public string? Nota { get; set; }

        /// <summary>Multa o sello: ya se presentó el recurso (o se pagó).</summary>
        [JsonPropertyName("atendida")] public bool Atendida { get; set; }
    }

    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static Expediente Leer(string? datos)
    {
        try
        {
            return string.IsNullOrWhiteSpace(datos) ? new Expediente() : JsonSerializer.Deserialize<Expediente>(datos, Json) ?? new Expediente();
        }
        catch (JsonException)
        {
            return new Expediente();
        }
    }

    public static string Escribir(Expediente e) => JsonSerializer.Serialize(e, Json);

    /// <summary>La fecha límite de un registro: su vencimiento o, en una multa sin atender, la del recurso (días naturales, conservador).</summary>
    public static DateOnly? Limite(Registro r) =>
        r.Clave == Multa ? (r.Atendida ? null : r.Vence?.AddDays(DiasParaRecurso)) : r.Vence;

    public static string Estado(Registro r, DateOnly hoy)
    {
        if (Limite(r) is not { } limite)
        {
            return r.Clave == Multa ? Vigente : SinFecha;
        }

        var dias = limite.DayNumber - hoy.DayNumber;
        return dias < 0 ? Vencido : dias <= DiasPrimerAviso ? PorVencer : Vigente;
    }

    public sealed record Aviso(string Titulo, string Mensaje);

    /// <summary>
    /// Los avisos de hoy para un negocio. El título lleva el permiso y el tramo (60 o 30 días) para que el freno de la campana
    /// no repita: cada tramo sale una vez.
    /// </summary>
    public static List<Aviso> Avisos(Expediente e, string organizacion, DateOnly hoy, bool compraAlcohol, bool tieneLicenciaDeAlcohol)
    {
        var avisos = new List<Aviso>();
        foreach (var r in e.Registros)
        {
            if (Limite(r) is not { } limite)
            {
                continue;
            }

            var dias = limite.DayNumber - hoy.DayNumber;
            if (r.Clave == Multa)
            {
                if (dias is >= 0 and <= DiasParaRecurso)
                {
                    avisos.Add(new($"Multa o sello: quedan {dias} día(s) para el recurso ({organizacion})",
                        $"{r.Nombre}: el recurso de reconsideración vence el {limite:dd/MM/yyyy}. Revísalo con el despacho."));
                }

                continue;
            }

            var tramo = dias < 0 ? "vencido" : dias <= DiasSegundoAviso ? "30 días" : dias <= DiasPrimerAviso ? "60 días" : null;
            if (tramo != null)
            {
                avisos.Add(new($"{r.Nombre}: {(dias < 0 ? "vencido" : "vence en menos de " + tramo)} ({organizacion}, {limite:yyyy-MM-dd})",
                    dias < 0
                        ? $"Venció el {limite:dd/MM/yyyy}. Sin él te pueden multar o clausurar: renuévalo y sube el nuevo."
                        : $"Vence el {limite:dd/MM/yyyy}. Junta los requisitos y renuévalo a tiempo; cuando lo tengas, súbelo en Mi negocio › Permisos."));
            }
        }

        if (hoy.Month == 1 && hoy.Day <= 15)
        {
            avisos.Add(new($"Refrendos del primer bimestre {hoy.Year} ({organizacion})",
                "Enero y febrero: refrenda la licencia de funcionamiento y, si vendes alcohol, la de bebidas alcohólicas; presenta el programa interno de protección civil y la bitácora de simulacros."));
        }

        if (compraAlcohol && !tieneLicenciaDeAlcohol && hoy.Month >= 3)
        {
            avisos.Add(new($"Compras alcohol y no vemos licencia de bebidas alcohólicas ({organizacion}, {hoy.Year})",
                "Tus facturas tienen cerveza, vino o licor. Si los vendes, necesitas licencia o refrendo del año: el inspector pide las facturas de lo que tienes en existencia. Si ya la tienes, súbela en Mi negocio › Permisos."));
        }

        return avisos;
    }
}
