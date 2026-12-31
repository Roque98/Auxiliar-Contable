using System;

namespace AuxiliarContable.Personal;

/// <summary>Reglas sin E/S de Personal y Contratos (se prueban solas).</summary>
public static class SituacionDelPersonal
{
    /// <summary>Lo que vence en estos días o menos se avisa.</summary>
    public const int DiasDeAviso = 30;

    /// <summary>
    /// La situación de un trabajador para los filtros: baja si ya salió; si no, por su tipo de contrato (LFT 35: por
    /// tiempo u obra determinada, temporada o indefinido; 39-A prueba; 39-B capacitación inicial).
    /// </summary>
    public static string DeTrabajador(DateTime? fechaBaja, string? tipoDeContrato, DateOnly hoy)
    {
        if (fechaBaja is { } b && DateOnly.FromDateTime(b) <= hoy)
        {
            return "baja";
        }

        return tipoDeContrato switch
        {
            "prueba" => "a_prueba",
            "capacitacion_inicial" => "capacitacion",
            "tiempo_determinado" or "obra_determinada" or "temporada" => "determinado",
            "indefinido" => "indefinido",
            _ => "sin_dato",
        };
    }

    public static int? DiasPara(DateTime? fin, DateOnly hoy) =>
        fin is { } f ? DateOnly.FromDateTime(f).DayNumber - hoy.DayNumber : null;

    /// <summary>vigente, por_vencer, vencido o sin_fecha.</summary>
    public static string Vigencia(DateTime? fin, DateOnly hoy) => DiasPara(fin, hoy) switch
    {
        null => "sin_fecha",
        < 0 => "vencido",
        <= DiasDeAviso => "por_vencer",
        _ => "vigente",
    };
}
