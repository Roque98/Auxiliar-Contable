using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using Volo.Abp.Domain.Entities;

namespace AuxiliarContable.Proveedores;

/// <summary>
/// Un renglón (concepto) de un CFDI del cliente: qué se compró o vendió, cuánto, en qué unidad y a qué precio. Se lee del
/// XML una vez (LectorDeRenglones) para comparar precios del mismo producto entre proveedores, en el tiempo y, de forma
/// anónima, contra lo que pagan otros clientes del despacho. Guarda emisor y receptor: si es compra o venta se decide con
/// el RFC del cliente al consultar.
/// </summary>
public class RenglonDeCfdi : BasicAggregateRoot<Guid>
{
    public const int MaxDescripcion = 300;
    public const int MaxNombre = 254;

    public Guid OrganizacionId { get; protected set; }
    public Guid DocumentoId { get; protected set; }
    public string? Uuid { get; protected set; }
    public DateOnly Fecha { get; protected set; }

    /// <summary>I ingreso, E egreso (nota de crédito)…</summary>
    public string TipoDeComprobante { get; protected set; } = "";

    public string EmisorRfc { get; protected set; } = "";
    public string EmisorNombre { get; protected set; } = "";
    public string ReceptorRfc { get; protected set; } = "";
    public string ReceptorNombre { get; protected set; } = "";
    public string Moneda { get; protected set; } = "MXN";
    public decimal TipoDeCambio { get; protected set; } = 1;
    public string ClaveProdServ { get; protected set; } = "";
    public string ClaveUnidad { get; protected set; } = "";
    public string Unidad { get; protected set; } = "";
    public string Descripcion { get; protected set; } = "";
    public decimal Cantidad { get; protected set; }
    public decimal ValorUnitario { get; protected set; }
    public decimal Importe { get; protected set; }
    public decimal Descuento { get; protected set; }

    protected RenglonDeCfdi()
    {
    }

    public RenglonDeCfdi(Guid id, Guid organizacionId, Guid documentoId, RenglonesDelCfdi.Cabecera c, RenglonesDelCfdi.Concepto r) : base(id)
    {
        OrganizacionId = organizacionId;
        DocumentoId = documentoId;
        Uuid = c.Uuid;
        Fecha = c.Fecha;
        TipoDeComprobante = c.Tipo;
        EmisorRfc = c.EmisorRfc;
        EmisorNombre = Corta(c.EmisorNombre, MaxNombre);
        ReceptorRfc = c.ReceptorRfc;
        ReceptorNombre = Corta(c.ReceptorNombre, MaxNombre);
        Moneda = c.Moneda;
        TipoDeCambio = c.TipoDeCambio;
        ClaveProdServ = r.ClaveProdServ;
        ClaveUnidad = r.ClaveUnidad;
        Unidad = Corta(r.Unidad, 30);
        Descripcion = Corta(r.Descripcion, MaxDescripcion);
        Cantidad = r.Cantidad;
        ValorUnitario = r.ValorUnitario;
        Importe = r.Importe;
        Descuento = r.Descuento;
    }

    /// <summary>Precio unitario en pesos, ya con el descuento.</summary>
    public decimal PrecioNeto => Cantidad == 0 ? 0 : (Importe - Descuento) / Cantidad * TipoDeCambio;

    private static string Corta(string s, int max) => s.Length <= max ? s : s[..max];
}

/// <summary>
/// Los conceptos de un CFDI con cantidad, unidad, valor unitario, importe y descuento, más la cabecera (fecha, tipo,
/// emisor, receptor, moneda). Solo los del comprobante. Sin DTD ni entidades externas: el XML lo manda un cliente.
/// </summary>
public static class RenglonesDelCfdi
{
    public const int Max = 500;

    public sealed record Cabecera(string? Uuid, DateOnly Fecha, string Tipo, string EmisorRfc, string EmisorNombre, string ReceptorRfc,
        string Moneda, decimal TipoDeCambio)
    {
        public string ReceptorNombre { get; init; } = "";
    }

    public sealed record Concepto(string ClaveProdServ, string ClaveUnidad, string Unidad, string Descripcion, decimal Cantidad,
        decimal ValorUnitario, decimal Importe, decimal Descuento);

    /// <summary>Null si no es un CFDI de comprobante (p. ej. de retenciones) o no se puede leer.</summary>
    public static (Cabecera Cabecera, List<Concepto> Conceptos)? Leer(byte[] xml)
    {
        try
        {
            var opciones = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true };
            using var lector = XmlReader.Create(new MemoryStream(xml), opciones);
            if (lector.MoveToContent() != XmlNodeType.Element || lector.LocalName != "Comprobante")
            {
                return null;
            }

            var fecha = DateTime.TryParse(lector.GetAttribute("Fecha"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var f)
                ? DateOnly.FromDateTime(f)
                : DateOnly.MinValue;
            var tipo = (lector.GetAttribute("TipoDeComprobante") ?? "").Trim().ToUpperInvariant();
            var moneda = (lector.GetAttribute("Moneda") ?? "MXN").Trim().ToUpperInvariant();
            var tc = Num(lector.GetAttribute("TipoCambio"));
            string emisorRfc = "", emisorNombre = "", receptorRfc = "", receptorNombre = "";
            string? uuid = null;
            var conceptos = new List<Concepto>();
            while (lector.Read())
            {
                if (lector.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                switch (lector.LocalName)
                {
                    case "Emisor" when lector.Depth == 1:
                        emisorRfc = (lector.GetAttribute("Rfc") ?? "").Trim().ToUpperInvariant();
                        emisorNombre = (lector.GetAttribute("Nombre") ?? "").Trim();
                        break;
                    case "Receptor" when lector.Depth == 1:
                        receptorRfc = (lector.GetAttribute("Rfc") ?? "").Trim().ToUpperInvariant();
                        receptorNombre = (lector.GetAttribute("Nombre") ?? "").Trim();
                        break;
                    case "Concepto" when lector.Depth == 2 && conceptos.Count < Max:
                        conceptos.Add(new Concepto(
                            (lector.GetAttribute("ClaveProdServ") ?? "").Trim(),
                            (lector.GetAttribute("ClaveUnidad") ?? "").Trim().ToUpperInvariant(),
                            (lector.GetAttribute("Unidad") ?? "").Trim(),
                            (lector.GetAttribute("Descripcion") ?? "").Trim(),
                            Num(lector.GetAttribute("Cantidad")),
                            Num(lector.GetAttribute("ValorUnitario")),
                            Num(lector.GetAttribute("Importe")),
                            Num(lector.GetAttribute("Descuento"))));
                        break;
                    case "TimbreFiscalDigital":
                        uuid = lector.GetAttribute("UUID")?.Trim().ToUpperInvariant();
                        break;
                }
            }

            return (new Cabecera(uuid, fecha, tipo, emisorRfc, emisorNombre, receptorRfc, moneda.Length == 0 ? "MXN" : moneda,
                moneda is "MXN" or "" || tc <= 0 ? 1 : tc) { ReceptorNombre = receptorNombre }, conceptos);
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private static decimal Num(string? s) =>
        decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;
}
