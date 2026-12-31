using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace AuxiliarContable.Sistema;

/// <summary>
/// Todo lo fiscal que trae un CFDI 4.0 (o 3.3) para filtrar la bitácora del sistema (Excel «Para claudio», hoja
/// Sistema): tipo, método y forma de pago, moneda, IVA por tasa (16, 8, 7, 0), exento, no objeto, retenciones, IEPS,
/// la proporción gravada y si es nómina o complemento de pago. Sin DTD ni entidades externas: el XML lo manda un cliente.
/// </summary>
public sealed record HuellaFiscal
{
    public string? Uuid { get; init; }
    public DateOnly? Fecha { get; init; }
    /// <summary>I ingreso, E egreso, T traslado, N nómina, P pago.</summary>
    public string Tipo { get; init; } = "I";
    public string? Serie { get; init; }
    public string? Folio { get; init; }
    public string EmisorRfc { get; init; } = "";
    public string? EmisorNombre { get; init; }
    public string? RegimenEmisor { get; init; }
    public string ReceptorRfc { get; init; } = "";
    public string? ReceptorNombre { get; init; }
    public string? UsoCfdi { get; init; }
    public string? MetodoPago { get; init; }
    public string? FormaPago { get; init; }
    public string Moneda { get; init; } = "MXN";
    public decimal TipoDeCambio { get; init; } = 1m;
    public decimal SubTotal { get; init; }
    public decimal Descuento { get; init; }
    public decimal Total { get; init; }
    /// <summary>Base e IVA por tasa en porcentaje («16», «8», «7», «0»).</summary>
    public Dictionary<string, (decimal Base, decimal Iva)> IvaPorTasa { get; init; } = new();
    public decimal BaseExenta { get; init; }
    public decimal BaseNoObjeto { get; init; }
    public decimal IvaRetenido { get; init; }
    public decimal IsrRetenido { get; init; }
    public decimal Ieps { get; init; }
    public string? PrimerConcepto { get; init; }
    public int Conceptos { get; init; }
    /// <summary>Complemento de pagos: cuántos documentos relacionados paga.</summary>
    public int DocumentosPagados { get; init; }

    /// <summary>Qué parte de la base causa IVA (16, 8, 7 o 0 %) frente a exento y no objeto; null si no hay base.</summary>
    public decimal? Proporcion
    {
        get
        {
            var gravada = IvaPorTasa.Values.Sum(x => x.Base);
            var total = gravada + BaseExenta + BaseNoObjeto;
            return total == 0 ? null : Math.Round(gravada / total * 100m, 2);
        }
    }

    /// <summary>Etiquetas de IVA para filtrar: «16», «8», «7», «0», «exento», «no_objeto».</summary>
    public IReadOnlyList<string> TratamientosDeIva =>
        IvaPorTasa.Keys.OrderByDescending(k => decimal.Parse(k, CultureInfo.InvariantCulture))
            .Concat(BaseExenta > 0 ? ["exento"] : Array.Empty<string>())
            .Concat(BaseNoObjeto > 0 ? ["no_objeto"] : Array.Empty<string>())
            .ToList();

    public static HuellaFiscal? Leer(byte[] xml)
    {
        XDocument doc;
        try
        {
            var opciones = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var lector = XmlReader.Create(new MemoryStream(xml), opciones);
            doc = XDocument.Load(lector);
        }
        catch (XmlException)
        {
            return null;
        }

        var raiz = doc.Root;
        if (raiz is null || raiz.Name.LocalName != "Comprobante")
        {
            return null;
        }

        XElement? Hijo(XElement e, string nombre) => e.Elements().FirstOrDefault(x => x.Name.LocalName == nombre);
        IEnumerable<XElement> Todos(XElement e, string nombre) => e.Descendants().Where(x => x.Name.LocalName == nombre);
        string? A(XElement? e, string nombre) => e?.Attribute(nombre)?.Value.Trim() is { Length: > 0 } v ? v : null;
        decimal N(XElement? e, string nombre) =>
            decimal.TryParse(A(e, nombre), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0m;

        var emisor = Hijo(raiz, "Emisor");
        var receptor = Hijo(raiz, "Receptor");
        var conceptos = Hijo(raiz, "Conceptos")?.Elements().Where(x => x.Name.LocalName == "Concepto").ToList() ?? [];

        var porTasa = new Dictionary<string, (decimal Base, decimal Iva)>();
        decimal exenta = 0, noObjeto = 0, ivaRet = 0, isrRet = 0, ieps = 0;
        foreach (var c in conceptos)
        {
            var impuestos = Hijo(c, "Impuestos");
            if (A(c, "ObjetoImp") == "01" || impuestos is null)
            {
                noObjeto += N(c, "Importe") - N(c, "Descuento");
                continue;
            }

            foreach (var t in Todos(impuestos, "Traslado"))
            {
                var impuesto = A(t, "Impuesto");
                if (impuesto == "003")
                {
                    ieps += N(t, "Importe");
                    continue;
                }

                if (impuesto != "002")
                {
                    continue;
                }

                if (A(t, "TipoFactor") == "Exento")
                {
                    exenta += N(t, "Base");
                    continue;
                }

                var tasa = Math.Round(N(t, "TasaOCuota") * 100m, 2).ToString("0.##", CultureInfo.InvariantCulture);
                porTasa.TryGetValue(tasa, out var x);
                porTasa[tasa] = (x.Base + N(t, "Base"), x.Iva + N(t, "Importe"));
            }

            foreach (var r in Todos(impuestos, "Retencion"))
            {
                if (A(r, "Impuesto") == "002") ivaRet += N(r, "Importe");
                else if (A(r, "Impuesto") == "001") isrRet += N(r, "Importe");
            }
        }

        // La nómina retiene ISR en sus deducciones (002 = ISR en el catálogo de la nómina).
        foreach (var d in Todos(raiz, "Deduccion").Where(d => A(d, "TipoDeduccion") == "002"))
        {
            isrRet += N(d, "Importe");
        }

        var timbre = Todos(raiz, "TimbreFiscalDigital").FirstOrDefault();
        return new HuellaFiscal
        {
            Uuid = A(timbre, "UUID")?.ToUpperInvariant(),
            Fecha = DateTime.TryParse(A(raiz, "Fecha"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? DateOnly.FromDateTime(f) : null,
            Tipo = A(raiz, "TipoDeComprobante")?.ToUpperInvariant() ?? "I",
            Serie = A(raiz, "Serie"),
            Folio = A(raiz, "Folio"),
            EmisorRfc = A(emisor, "Rfc")?.ToUpperInvariant() ?? "",
            EmisorNombre = A(emisor, "Nombre"),
            RegimenEmisor = A(emisor, "RegimenFiscal"),
            ReceptorRfc = A(receptor, "Rfc")?.ToUpperInvariant() ?? "",
            ReceptorNombre = A(receptor, "Nombre"),
            UsoCfdi = A(receptor, "UsoCFDI"),
            MetodoPago = A(raiz, "MetodoPago")?.ToUpperInvariant(),
            FormaPago = A(raiz, "FormaPago"),
            Moneda = A(raiz, "Moneda")?.ToUpperInvariant() ?? "MXN",
            TipoDeCambio = N(raiz, "TipoCambio") is var tc && tc > 0 ? tc : 1m,
            SubTotal = N(raiz, "SubTotal"),
            Descuento = N(raiz, "Descuento"),
            Total = N(raiz, "Total"),
            IvaPorTasa = porTasa,
            BaseExenta = exenta,
            BaseNoObjeto = noObjeto,
            IvaRetenido = ivaRet,
            IsrRetenido = isrRet,
            Ieps = ieps,
            PrimerConcepto = A(conceptos.FirstOrDefault(), "Descripcion"),
            Conceptos = conceptos.Count,
            DocumentosPagados = Todos(raiz, "DoctoRelacionado").Count(),
        };
    }
}
