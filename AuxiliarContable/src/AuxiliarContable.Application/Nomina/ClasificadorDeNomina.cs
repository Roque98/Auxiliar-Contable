using System;
using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.Bancos;

namespace AuxiliarContable.Nomina;

/// <summary>
/// Propone de qué es un documento de nómina (materia, qué es y fundamento) y a qué trabajadores toca, con el nombre del
/// archivo y lo que se leyó. Si no reconoce a nadie o reconoce a varios sin poder separar, va a «Información en general».
/// </summary>
public static class ClasificadorDeNomina
{
    public sealed record Propuesta(string Materia, string Detalle, string Fundamento, List<Guid> Trabajadores);

    public sealed record TrabajadorConocido(Guid Id, string NombreCompleto, string? Rfc, string? Curp, string? Nss);

    /// <summary>De lo más específico a lo más general: la primera regla que coincide gana.</summary>
    private static readonly (string[] Claves, string Materia, string Detalle, string Fundamento)[] Reglas =
    [
        (["cfdi de nomina", "recibo de nomina timbrado"], "lisr", "Recibo de nómina timbrado (CFDI)", "LISR 99-III (CFDI de nómina); LISR 94 y 96 (sueldos y retención)"),
        (["idse", "aviso de alta", "aviso de baja", "modificacion de salario", "reingreso", "afiliacion"], "imss", "IDSE: altas, bajas y modificaciones",
            "LSS 15-I (inscribir y avisar altas, bajas y cambios de salario)"),
        (["sipare", "linea de captura", "formato de pago imss"], "imss", "SIPARE: línea de captura y pago",
            "LSS 15-III y 39 (determinar y pagar las cuotas a más tardar el día 17)"),
        (["sua", "cedula de determinacion", "emision mensual", "emision bimestral", "ema", "eba", "cuotas obrero"], "imss", "SUA: cédula de cuotas",
            "LSS 15-III y 39 (cuotas obrero-patronales); LINFONAVIT 29-II (aportaciones bimestrales)"),
        (["incapacidad", "riesgo de trabajo", "st-7", "st7", "prima de riesgo"], "imss", "Incapacidades y riesgos de trabajo",
            "LSS 41 a 74 (riesgos de trabajo y prima); LSS 96 a 101 (enfermedad general)"),
        (["infonavit", "aviso de retencion", "suspension de descuentos", "credito de vivienda"], "infonavit", "Crédito o aportaciones INFONAVIT",
            "LINFONAVIT 29-II y III (aportaciones del 5 % y descuentos por crédito)"),
        (["fonacot"], "fonacot", "Descuentos FONACOT", "LFT 132-XXVI y 110-VII (retener y enterar los abonos al INFONACOT)"),
        (["dc-3", "dc3", "dc-4", "capacitacion", "nom-035", "nom035", "comision mixta", "stps", "prevision social", "seguridad e higiene"],
            "prevision_social", "Previsión social: capacitación, comisiones y NOM", "LFT 132-XV y XVI, 153-A y 153-V (capacitación y constancias DC-3); NOM-035-STPS-2018"),
        (["constancia de sueldos", "retencion de isr", "isr retenido", "declaracion informativa", "subsidio"], "lisr", "ISR de sueldos",
            "LISR 94, 96 y 99 (sueldos, retención mensual y constancias)"),
        (["lista de raya", "nomina", "recibo de pago", "incidencia", "asistencia", "vacaciones", "aguinaldo", "finiquito", "liquidacion",
          "contrato individual", "contrato de trabajo", "horas extra", "ptu", "reparto de utilidades"],
            "lft", "Nómina, incidencias y prestaciones", "LFT 804 (lista de raya, recibos, controles de asistencia y contratos que el patrón conserva)"),
    ];

    public static Propuesta Proponer(string texto, IReadOnlyList<TrabajadorConocido> trabajadores)
    {
        var t = " " + DeteccionDeBanco.Normalizar(texto).Replace('_', ' ').Replace('.', ' ') + " ";
        var regla = Reglas.FirstOrDefault(r => r.Claves.Any(k => t.Contains(k.Length <= 4 ? $" {k} " : k)));
        var quienes = Reconocer(t, trabajadores);
        return regla.Materia == null
            ? new Propuesta("otros", "Otro documento de nómina", "", quienes)
            : new Propuesta(regla.Materia, regla.Detalle, regla.Fundamento, quienes);
    }

    /// <summary>Por RFC, CURP o NSS; si no, por el nombre completo o nombre y primer apellido (sin acentos).</summary>
    public static List<Guid> Reconocer(string textoNormalizado, IReadOnlyList<TrabajadorConocido> trabajadores)
    {
        var t = textoNormalizado;
        bool Tiene(string? dato) => !string.IsNullOrWhiteSpace(dato) && dato.Trim().Length >= 10 && t.Contains(DeteccionDeBanco.Normalizar(dato.Trim()));
        return trabajadores.Where(w =>
        {
            if (Tiene(w.Rfc) || Tiene(w.Curp) || Tiene(w.Nss))
            {
                return true;
            }

            var partes = DeteccionDeBanco.Normalizar(w.NombreCompleto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return partes.Length >= 2 && t.Contains(string.Join(' ', partes.Take(2)));
        }).Select(w => w.Id).ToList();
    }
}
