using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace AuxiliarContable.Sistema;

/// <summary>
/// Lee un complemento de pago (CFDI tipo P, Pagos 1.0 o 2.0): cada pago con su fecha, forma, moneda y monto, y las
/// facturas que paga con su parcialidad, saldo anterior, lo pagado y el saldo insoluto. Sin DTD ni entidades externas.
/// </summary>
public static class ComplementoDePago
{
    public sealed record Documento(string Uuid, string? SerieFolio, int? Parcialidad, decimal SaldoAnterior, decimal Pagado, decimal SaldoInsoluto, string? Moneda);

    public sealed record Pago(string? Fecha, string? Forma, string? Moneda, decimal Monto, IReadOnlyList<Documento> Documentos);

    /// <summary>Los pagos del complemento; vacío si no es un CFDI de pago o no se puede leer.</summary>
    public static IReadOnlyList<Pago> Leer(byte[] xml)
    {
        XDocument doc;
        try
        {
            var opciones = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var lector = XmlReader.Create(new MemoryStream(xml), opciones);
            doc = XDocument.Load(lector);
        }
        catch (Exception e) when (e is XmlException or InvalidOperationException)
        {
            return [];
        }

        if (!string.Equals((string?)doc.Root?.Attribute("TipoDeComprobante"), "P", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        static decimal Num(XElement e, string atributo) =>
            decimal.TryParse((string?)e.Attribute(atributo), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : 0m;

        return doc.Descendants().Where(e => e.Name.LocalName == "Pago").Select(p => new Pago(
            (string?)p.Attribute("FechaPago"),
            (string?)p.Attribute("FormaDePagoP"),
            (string?)p.Attribute("MonedaP"),
            Num(p, "Monto"),
            p.Elements().Where(e => e.Name.LocalName == "DoctoRelacionado").Select(d => new Documento(
                ((string?)d.Attribute("IdDocumento") ?? "").Trim().ToUpperInvariant(),
                string.Join("-", new[] { (string?)d.Attribute("Serie"), (string?)d.Attribute("Folio") }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } sf ? sf : null,
                int.TryParse((string?)d.Attribute("NumParcialidad"), out var n) ? n : null,
                Num(d, "ImpSaldoAnt"), Num(d, "ImpPagado"), Num(d, "ImpSaldoInsoluto"),
                (string?)d.Attribute("MonedaDR"))).ToList())).ToList();
    }
}
