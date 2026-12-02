using System;
using System.Linq;
using System.Text;
using AuxiliarContable.Carpeta;
using AuxiliarContable.Contabilidad;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using Shouldly;
using UglyToad.PdfPig;
using Xunit;

namespace AuxiliarContable.Carpeta;

/// <summary>La carpeta registrador en PDF: orden, tamaño carta, los PDF del cliente tal cual y la factura desde su XML.</summary>
public class ArmadorDeCarpetaTests
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Serie="A" Folio="15"
          Fecha="2026-11-05T10:00:00" SubTotal="1000.00" Total="1160.00" Moneda="MXN" TipoDeComprobante="I" FormaPago="03" MetodoPago="PUE" LugarExpedicion="62000">
          <cfdi:Emisor Rfc="AAA010101AAA" Nombre="PANADERIA DE PRUEBA" RegimenFiscal="612"/>
          <cfdi:Receptor Rfc="XAXX010101000" Nombre="PUBLICO EN GENERAL" UsoCFDI="S01" RegimenFiscalReceptor="616" DomicilioFiscalReceptor="62000"/>
          <cfdi:Conceptos><cfdi:Concepto ClaveProdServ="50181900" Cantidad="10" ClaveUnidad="H87" Descripcion="Pan dulce" ValorUnitario="100.00" Importe="1000.00"/></cfdi:Conceptos>
          <cfdi:Impuestos TotalImpuestosTrasladados="160.00"/>
          <cfdi:Complemento><tfd:TimbreFiscalDigital UUID="aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee" FechaTimbrado="2026-11-05T10:01:00" NoCertificadoSAT="0001" RfcProvCertif="PAC010101AAA"/></cfdi:Complemento>
        </cfdi:Comprobante>
        """;

    // Un PNG de 1×1 válido.
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static byte[] PdfDeUnaHoja(string texto)
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        return Document.Create(c => c.Page(p => { p.Size(PageSizes.A4); p.Content().Text(texto); })).GeneratePdf();
    }

    [Fact]
    public void Arma_portada_estados_de_cuenta_ingresos_egresos_y_pendientes_en_carta()
    {
        var estado = new ArchivoDeLaCarpeta("estado.pdf", "application/pdf", PdfDeUnaHoja("ESTADO DEL BANCO"));
        var factura = new ArchivoDeLaCarpeta("f.xml", "text/xml", Encoding.UTF8.GetBytes(Xml));
        var ticket = new ArchivoDeLaCarpeta("ticket.png", "image/png", Png);
        var comprobante = new ArchivoDeLaCarpeta("comp.pdf", "application/pdf", PdfDeUnaHoja("COMPROBANTE SPEI"));
        var roto = new ArchivoDeLaCarpeta("roto.pdf", "application/pdf", [1, 2, 3]);
        var cobro = new OperacionDeLaCarpeta(new DateTime(2026, 11, 5), SentidoDeOperacion.Entrada, 1160m, "Venta de pan", "Público en general",
            EstadoDePata.Ligada, "AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE", null, factura,
            EstadoDePata.Ligada, FormaDeTransaccion.Banco, "REF123", null, null, ticket, false,
            EstadoDePata.NoHay, "No hay ticket", null);
        var pago = new OperacionDeLaCarpeta(new DateTime(2026, 11, 20), SentidoDeOperacion.Salida, 500m, "Harina", "Molino",
            EstadoDePata.Pendiente, null, null, null,
            EstadoDePata.Ligada, FormaDeTransaccion.Banco, "SPEI9", null, null, comprobante, false,
            EstadoDePata.Ligada, null, roto);
        var primero = new OperacionDeLaCarpeta(new DateTime(2026, 11, 2), SentidoDeOperacion.Salida, 100m, "Gas", "Gasera",
            EstadoDePata.NoHay, null, "No se facturó", null, EstadoDePata.Ligada, FormaDeTransaccion.Efectivo, null, null, null, null, false,
            EstadoDePata.NoHay, "Sin ticket", null);

        var armada = ArmadorDeCarpeta.Armar(new DatosDeLaCarpeta("Panadería de prueba", 2026, 11, new DateTime(2026, 12, 1), [estado], [pago, cobro, primero]));
        var pdf = armada.Pdf;
        // Dónde empieza cada sección (la portada es la 1), en el resultado y en las palabras clave del PDF.
        armada.Secciones["estados"].ShouldBe(2);
        armada.Secciones["ingresos"].ShouldBe(4);
        armada.Secciones["egresos"].ShouldBe(7);
        armada.Secciones["pendientes"].ShouldBe(12);
        armada.Hojas.ShouldBe(12);

        if (Environment.GetEnvironmentVariable("CARPETA_MUESTRA") is { Length: > 0 } ruta)
        {
            System.IO.File.WriteAllBytes(ruta, pdf);    // para verla a mano
        }

        using var doc = PdfDocument.Open(pdf);
        var hojas = doc.GetPages().Select(p => (Texto: p.Text, p.Width, p.Height)).ToList();
        // Portada, separador, estado, INGRESOS, factura, ficha, EGRESOS, ficha día 2, ticket roto (aviso), ficha día 20, comprobante, pendientes.
        hojas.Count.ShouldBe(12);
        hojas[0].Texto.ShouldContain("CARPETA");
        hojas[0].Texto.ShouldContain("hoja 7");                // el contenido de la portada sabe dónde empieza cada sección
        doc.Information.Keywords.ShouldBe("carpeta-del-mes;estados=2;ingresos=4;egresos=7;pendientes=12");
        hojas[2].Texto.ShouldContain("ESTADO DEL BANCO");
        hojas[3].Texto.ShouldContain("INGRESOS");
        hojas[4].Texto.ShouldContain("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
        hojas[4].Texto.ShouldContain("Pan dulce");
        hojas[5].Texto.ShouldContain("FICHA DE TRANSACCIÓN");
        hojas[6].Texto.ShouldContain("EGRESOS");
        hojas[7].Texto.ShouldContain("Gasera");                 // del día 2 al 20: en orden
        hojas[8].Texto.ShouldContain("no se pudo integrar");
        hojas[10].Texto.ShouldContain("COMPROBANTE SPEI");
        hojas[11].Texto.ShouldContain("PENDIENTES");
        hojas[11].Texto.ShouldContain("Molino");
        // Las hojas propias son carta (612 × 792 puntos); los PDF del cliente quedan como vinieron.
        hojas.Where((_, i) => i is not 2 and not 10).ShouldAllBe(h => Math.Abs(h.Width - 612) < 1 && Math.Abs(h.Height - 792) < 1);
    }

    [Fact]
    public void Lee_la_factura_desde_su_xml_y_no_acepta_otra_cosa()
    {
        var f = FacturaParaImprimir.Leer(Encoding.UTF8.GetBytes(Xml))!;
        f.EmisorRfc.ShouldBe("AAA010101AAA");
        f.Conceptos.Single().Descripcion.ShouldBe("Pan dulce");
        f.Uuid.ShouldBe("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
        f.TipoLegible.ShouldBe("Ingreso");
        FacturaParaImprimir.Leer(Encoding.UTF8.GetBytes("<x/>")).ShouldBeNull();
        FacturaParaImprimir.Leer(Encoding.UTF8.GetBytes("<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///etc/passwd\">]><Comprobante>&e;</Comprobante>")).ShouldBeNull();
    }

    [Fact]
    public void Un_ticket_deslavado_y_borroso_sale_con_contraste_y_nitidez_y_lo_que_no_es_imagen_no()
    {
        using var bmp = new SkiaSharp.SKBitmap(400, 300);
        using (var c = new SkiaSharp.SKCanvas(bmp))
        {
            c.Clear(new SkiaSharp.SKColor(170, 170, 170));                     // papel gris
            using var tinta = new SkiaSharp.SKPaint { Color = new SkiaSharp.SKColor(120, 120, 120), ImageFilter = SkiaSharp.SKImageFilter.CreateBlur(3, 3) };
            for (var i = 0; i < 8; i++)
            {
                c.DrawRect(30, 30 + i * 30, 300, 8, tinta);                      // renglones borrosos
            }
        }

        using var png = SkiaSharp.SKImage.FromBitmap(bmp).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var m = MejoraDeImagen.Mejorar(png.ToArray())!;
        m.Ajustada.ShouldBeTrue();
        m.Borrosa.ShouldBeTrue();
        using var salida = SkiaSharp.SKBitmap.Decode(m.Jpeg);
        var (bajo, alto) = MejoraDeImagen.Extremos(salida);
        (alto - bajo).ShouldBeGreaterThan(150);                                // ya no es gris sobre gris

        MejoraDeImagen.Mejorar([1, 2, 3]).ShouldBeNull();
    }
}
