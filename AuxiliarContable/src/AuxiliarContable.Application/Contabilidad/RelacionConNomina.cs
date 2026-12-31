using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// ¿Una operación tiene que ver con la nómina? (Excel «Para claudio»: «cuando detectes que algo no está relacionado con
/// nómina, pintarás ese círculo de un color específico»). Por palabras de nómina y seguridad social en la descripción o
/// la contraparte, o porque la contraparte es un trabajador.
/// </summary>
public static class RelacionConNomina
{
    public const string MotivoDetectado = "No tiene que ver con nómina";

    private static readonly string[] Palabras =
    [
        "nomina", "sueldo", "salario", "aguinaldo", "finiquito", "liquidacion", "vacaciones", "prima vacacional", "imss",
        "infonavit", "fonacot", "sipare", "sua ", "idse", "cuotas obrero", "impuesto sobre nomina", "isn ", "asimilado",
        "ptu", "reparto de utilidades", "lista de raya", "raya ", "bono ", "gratificacion", "horas extra", "incapacidad",
        "pension alimenticia", "trabajador", "empleado",
    ];

    public static bool Tiene(string? descripcion, string? contraparte, IReadOnlyCollection<string> nombresDeTrabajadores)
    {
        var texto = $" {Normalizar(descripcion)} {Normalizar(contraparte)} ";
        if (Palabras.Any(p => texto.Contains(p, StringComparison.Ordinal)))
        {
            return true;
        }

        var c = Normalizar(contraparte);
        return c.Length > 0 && nombresDeTrabajadores.Any(n => Normalizar(n) is { Length: > 5 } nn && (c.Contains(nn) || nn.Contains(c)));
    }

    private static string Normalizar(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
        {
            return "";
        }

        var sb = new StringBuilder();
        foreach (var ch in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString().Trim();
    }
}
