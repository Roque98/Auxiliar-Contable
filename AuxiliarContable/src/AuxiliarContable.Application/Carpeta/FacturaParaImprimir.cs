using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace AuxiliarContable.Carpeta;

/// <summary>
/// Lo que se imprime de un CFDI cuando el cliente solo tiene el XML: comprobante, emisor, receptor, conceptos, impuestos
/// y timbre. Es una hoja de consulta para el archivo físico, no la representación impresa oficial: el comprobante es el
/// XML. Sin DTD ni entidades externas (el XML lo manda un cliente).
/// </summary>
public sealed record FacturaParaImprimir(
    string? Version, string? Serie, string? Folio, string? Fecha, string? Tipo, string? FormaPago, string? MetodoPago,
    string? Moneda, string? LugarExpedicion, string? SubTotal, string? Descuento, string? Total,
    string? EmisorRfc, string? EmisorNombre, string? EmisorRegimen,
    string? ReceptorRfc, string? ReceptorNombre, string? ReceptorUso, string? ReceptorRegimen, string? ReceptorDomicilio,
    IReadOnlyList<ConceptoParaImprimir> Conceptos, string? Trasladados, string? Retenidos,
    string? Uuid, string? FechaTimbrado, string? CertificadoSat, string? RfcProvCertif)
{
    public const int MaxConceptos = 80;

    public static FacturaParaImprimir? Leer(byte[] xml)
    {
        try
        {
            var opciones = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var lector = XmlReader.Create(new MemoryStream(xml), opciones);
            var raiz = XDocument.Load(lector).Root;
            if (raiz is null || raiz.Name.LocalName != "Comprobante")
            {
                return null;
            }

            string? A(XElement? e, string nombre) => e?.Attributes().FirstOrDefault(a => a.Name.LocalName == nombre)?.Value.Trim();
            XElement? Hijo(XElement? e, string nombre) => e?.Elements().FirstOrDefault(x => x.Name.LocalName == nombre);

            var emisor = Hijo(raiz, "Emisor");
            var receptor = Hijo(raiz, "Receptor");
            var impuestos = Hijo(raiz, "Impuestos");
            var timbre = Hijo(raiz, "Complemento")?.Elements().FirstOrDefault(x => x.Name.LocalName == "TimbreFiscalDigital");
            var conceptos = (Hijo(raiz, "Conceptos")?.Elements().Where(x => x.Name.LocalName == "Concepto") ?? [])
                .Take(MaxConceptos)
                .Select(c => new ConceptoParaImprimir(A(c, "ClaveProdServ"), A(c, "Cantidad"), A(c, "ClaveUnidad") ?? A(c, "Unidad"),
                    A(c, "Descripcion"), A(c, "ValorUnitario"), A(c, "Importe")))
                .ToList();
            return new FacturaParaImprimir(A(raiz, "Version"), A(raiz, "Serie"), A(raiz, "Folio"), A(raiz, "Fecha"),
                A(raiz, "TipoDeComprobante"), A(raiz, "FormaPago"), A(raiz, "MetodoPago"), A(raiz, "Moneda"),
                A(raiz, "LugarExpedicion"), A(raiz, "SubTotal"), A(raiz, "Descuento"), A(raiz, "Total"),
                A(emisor, "Rfc"), A(emisor, "Nombre"), A(emisor, "RegimenFiscal"),
                A(receptor, "Rfc"), A(receptor, "Nombre"), A(receptor, "UsoCFDI"), A(receptor, "RegimenFiscalReceptor"),
                A(receptor, "DomicilioFiscalReceptor"),
                conceptos, A(impuestos, "TotalImpuestosTrasladados"), A(impuestos, "TotalImpuestosRetenidos"),
                A(timbre, "UUID")?.ToUpperInvariant(), A(timbre, "FechaTimbrado"), A(timbre, "NoCertificadoSAT"), A(timbre, "RfcProvCertif"));
        }
        catch (XmlException)
        {
            return null;
        }
    }

    public string TipoLegible => Tipo switch
    {
        "I" => "Ingreso",
        "E" => "Egreso (nota de crédito)",
        "P" => "Pago (complemento)",
        "N" => "Nómina",
        "T" => "Traslado",
        _ => Tipo ?? "",
    };
}

public sealed record ConceptoParaImprimir(string? Clave, string? Cantidad, string? Unidad, string? Descripcion, string? ValorUnitario, string? Importe);
