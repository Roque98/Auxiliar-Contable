using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Lee de la constancia de situación fiscal de un proveedor o cliente (el PDF del SAT) su RFC, su nombre o razón social,
/// su régimen y su código postal, para prellenar «Agregar proveedor». El archivo no se guarda: solo se lee en memoria.
/// Si es una foto o un escaneo sin texto, no se puede.
/// </summary>
public static class ConstanciaDeTercero
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public sealed record Datos(string Rfc, string Nombre, string? Regimen, string? CodigoPostal);

    private static readonly Regex Rfc = new(@"RFC\s*:\s*([A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3})\b", RegexOptions.IgnoreCase);
    private static readonly Regex Razon = new(@"Denominaci[óo]n\s*/?\s*Raz[óo]n\s*Social\s*:\s*(.+?)\s*(?:R[ée]gimen\s*Capital|Nombre\s*Comercial|Fecha\s*inicio|Estatus|$)", RegexOptions.IgnoreCase);
    private static readonly Regex Fisica = new(@"Nombre\s*\(s\)\s*:\s*(.+?)\s*Primer\s*Apellido\s*:\s*(.+?)\s*Segundo\s*Apellido\s*:\s*(.*?)\s*(?:Fecha|Estatus|Nombre\s*Comercial|$)", RegexOptions.IgnoreCase);
    private static readonly Regex Cp = new(@"C[óo]digo\s*Postal\s*:\s*(\d{5})", RegexOptions.IgnoreCase);
    private static readonly Regex Regimen = new(@"R[ée]gimen\s+(?!Capital|Fecha)((?:(?!R[ée]gimen)[^\d:]){4,90}?)\s+\d{2}/\d{2}/\d{4}", RegexOptions.IgnoreCase);

    /// <summary>Null si no es una constancia que se pueda leer.</summary>
    public static Datos? Leer(byte[] pdf)
    {
        try
        {
            using var doc = PdfDocument.Open(pdf);
            var texto = string.Join(" ", doc.GetPages().Take(3).Select(p => string.Join(" ", p.GetWords().Select(w => w.Text))));
            return DelTexto(texto);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Del texto de la constancia (para probar sin PDF).</summary>
    public static Datos? DelTexto(string texto)
    {
        texto = Regex.Replace(texto, @"\s+", " ");
        if (Rfc.Match(texto) is not { Success: true } rfc)
        {
            return null;
        }

        string? nombre = null;
        if (Razon.Match(texto) is { Success: true } r && r.Groups[1].Value.Trim().Length > 1)
        {
            nombre = r.Groups[1].Value.Trim();
        }
        else if (Fisica.Match(texto) is { Success: true } f)
        {
            nombre = string.Join(' ', new[] { f.Groups[1].Value, f.Groups[2].Value, f.Groups[3].Value }.Select(x => x.Trim()).Where(x => x.Length > 0));
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            return null;
        }

        var regimen = Regimen.Match(texto) is { Success: true } g ? "Régimen " + g.Groups[1].Value.Trim() : null;
        return new Datos(rfc.Groups[1].Value.ToUpperInvariant(), Recortar(nombre, 120), regimen is null ? null : Recortar(regimen, 150),
            Cp.Match(texto) is { Success: true } c ? c.Groups[1].Value : null);
    }

    private static string Recortar(string s, int max) => s.Length > max ? s[..max].Trim() : s;
}
