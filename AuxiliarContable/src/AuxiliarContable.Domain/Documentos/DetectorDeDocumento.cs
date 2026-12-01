using System;
using AuxiliarContable.Files;

namespace AuxiliarContable.Documentos;

/// <summary>
/// El tipo de un archivo MIRANDO SUS BYTES, como <see cref="DetectorDeImagen"/>: el
/// <c>Content-Type</c> y la extensión los elige quien sube y pueden mentir. Lo que no se
/// reconoce se rechaza; así nunca se guarda (ni se sirve después) un HTML o un ejecutable
/// disfrazado.
/// </summary>
public static class DetectorDeDocumento
{
    public const string Pdf = "application/pdf";
    public const string Xml = "application/xml";

    /// <summary>Excel (.xlsx): solo se acepta donde se pide (control interno, nómina), no en cualquier subida.</summary>
    public const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>
    /// ¿Es un libro de Excel (.xlsx)? Un .zip con «[Content_Types].xml» y «xl/workbook.xml». Solo se lee el índice del zip
    /// (no se descomprime nada). El viejo .xls binario no se acepta.
    /// </summary>
    public static bool EsLibroDeExcel(byte[] bytes)
    {
        if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B || bytes[2] != 0x03 || bytes[3] != 0x04)
        {
            return false;
        }

        try
        {
            using var zip = new System.IO.Compression.ZipArchive(new System.IO.MemoryStream(bytes), System.IO.Compression.ZipArchiveMode.Read);
            return zip.GetEntry("[Content_Types].xml") != null && zip.GetEntry("xl/workbook.xml") != null;
        }
        catch (System.IO.InvalidDataException)
        {
            return false;
        }
    }

    private static readonly byte[] FirmaPdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>El tipo MIME real, o null si no es un formato que se acepte.</summary>
    public static string? Detectar(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(FirmaPdf))
        {
            return Pdf;
        }

        if (EsXml(bytes))
        {
            return Xml;
        }

        return DetectorDeImagen.Detectar(bytes) switch
        {
            FormatoDeImagen.Jpeg => "image/jpeg",
            FormatoDeImagen.Png => "image/png",
            FormatoDeImagen.WebP => "image/webp",
            _ => null,
        };
    }

    /// <summary>
    /// Un CFDI es XML: empieza (tras un BOM o espacios) por <c>&lt;?xml</c> o por un elemento.
    /// Se exige además que NO contenga <c>&lt;!DOCTYPE</c>: un CFDI nunca lo trae, y es la puerta
    /// de las entidades externas (XXE) y de las «bombas» de expansión.
    /// </summary>
    private static bool EsXml(ReadOnlySpan<byte> bytes)
    {
        var resto = bytes.StartsWith(Bom) ? bytes[Bom.Length..] : bytes;
        var i = 0;
        while (i < resto.Length && (resto[i] == ' ' || resto[i] == '\t' || resto[i] == '\r' || resto[i] == '\n'))
        {
            i++;
        }

        if (i >= resto.Length || resto[i] != '<')
        {
            return false;
        }

        return resto.IndexOf("<!DOCTYPE"u8) < 0;
    }
}
