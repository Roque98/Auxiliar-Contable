using System.Globalization;
using System.Linq;
using System.Text;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;

namespace AuxiliarContable.Bancos;

/// <summary>Qué parece cada archivo de bancos y los datos de su cuenta, a partir de lo que leyó el motor.</summary>
public static class DeteccionDeBanco
{
    /// <summary>Con periodo impreso es estado de cuenta; sin él, un reporte de movimientos (lo que se baja de la banca en línea).</summary>
    public static string Clase(TipoDeDocumento tipo, CuentaLeida? cuenta)
    {
        if (tipo == TipoDeDocumento.ComprobanteDePago)
        {
            return "transferencia";
        }

        if (cuenta != null && Normalizar(cuenta.Tipo).Contains("inversion"))
        {
            return "inversiones";
        }

        return cuenta == null || (cuenta.PeriodoInicial != null && cuenta.PeriodoFinal != null) ? "estado_de_cuenta" : "reporte_de_movimientos";
    }

    public static string? TipoDeCuenta(CuentaLeida? cuenta)
    {
        var t = Normalizar(cuenta?.Tipo);
        if (t.Length == 0)
        {
            return null;
        }

        return t.Contains("credito") || t.Contains("tdc") ? "credito"
            : t.Contains("inversion") ? "inversion"
            : t.Contains("sofipo") || t.Contains("ahorro y prestamo") || t.Contains("popular") ? "sofipo"
            : "debito";
    }

    /// <summary>Los últimos 4 dígitos de la cuenta (o de la CLABE si no imprimió la cuenta).</summary>
    public static string? Terminacion(CuentaLeida? cuenta)
    {
        var digitos = new string((string.IsNullOrWhiteSpace(cuenta?.Cuenta) ? cuenta?.Clabe ?? "" : cuenta!.Cuenta).Where(char.IsDigit).ToArray());
        return digitos.Length >= 4 ? digitos[^4..] : null;
    }

    public static decimal? Saldo(CuentaLeida? cuenta, bool inicial)
    {
        var claves = inicial ? new[] { "saldo inicial", "saldo anterior" } : new[] { "saldo final", "saldo actual", "saldo al corte" };
        var r = cuenta?.Cuadre.FirstOrDefault(c => claves.Any(k => Normalizar(c.Concepto).Contains(k)));
        return r?.Declarado ?? r?.Calculado;
    }

    public static string Normalizar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "";
        }

        var sb = new StringBuilder();
        foreach (var ch in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        return sb.ToString();
    }
}
