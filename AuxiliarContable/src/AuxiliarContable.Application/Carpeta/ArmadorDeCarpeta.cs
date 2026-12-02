using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AuxiliarContable.Contabilidad;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UglyToad.PdfPig;

namespace AuxiliarContable.Carpeta;

/// <summary>Un archivo de la bóveda tal cual (PDF o imagen).</summary>
public sealed record ArchivoDeLaCarpeta(string Nombre, string TipoMime, byte[] Contenido)
{
    public bool EsPdf => TipoMime.Contains("pdf", StringComparison.OrdinalIgnoreCase) || Nombre.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    public bool EsXml => TipoMime.Contains("xml", StringComparison.OrdinalIgnoreCase) || Nombre.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Una operación del mes con sus tres patas y lo que hay de cada una.</summary>
public sealed record OperacionDeLaCarpeta(
    DateTime Fecha, SentidoDeOperacion Sentido, decimal? Importe, string Descripcion, string? Contraparte,
    EstadoDePata Factura, string? Uuid, string? FacturaMotivo, ArchivoDeLaCarpeta? FacturaArchivo,
    EstadoDePata Transaccion, FormaDeTransaccion? Forma, string? Referencia, string? ClaveDeMovimiento, string? TransaccionMotivo,
    ArchivoDeLaCarpeta? TransaccionArchivo, bool TransaccionEnElEstadoDeCuenta,
    EstadoDePata Control, string? ControlMotivo, ArchivoDeLaCarpeta? ControlArchivo);

/// <summary>La carpeta y en qué hoja empieza cada sección (1 = la portada).</summary>
public sealed record CarpetaArmada(byte[] Pdf, IReadOnlyDictionary<string, int> Secciones, int Hojas);

public sealed record DatosDeLaCarpeta(
    string Cliente, int Anio, int Mes, DateTime Generada,
    IReadOnlyList<ArchivoDeLaCarpeta> EstadosDeCuenta, IReadOnlyList<OperacionDeLaCarpeta> Operaciones);

/// <summary>
/// La carpeta registrador del mes en PDF tamaño carta, en el orden en que la arma el contador: portada, estados de
/// cuenta, separador INGRESOS con cada cobro del día 1 al último (factura, ticket y ficha de la transacción con su
/// captura), separador EGRESOS igual, y al final lo que está pendiente. Los PDF del cliente entran tal cual (se unen con
/// qpdf); las imágenes van en su hoja; lo que no se puede leer deja una hoja que lo dice.
/// </summary>
public static class ArmadorDeCarpeta
{
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");
    private static readonly string[] Meses = ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    private const string Tinta = "#14213D";
    private const string Gris = "#3B5B85";          // el texto secundario: azul, no gris
    private const string Linea = "#C9D6EA";
    private const string Marino = "#1E3A5F";
    private const string Fondo = "#EEF3FA";
    private const string ColorEstados = "#1D4ED8";
    private const string ColorIngresos = "#15803D";
    private const string ColorEgresos = "#B45309";
    private const string ColorPendientes = "#B91C1C";

    static ArmadorDeCarpeta()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <summary>Solo el PDF.</summary>
    public static byte[] Pdf(DatosDeLaCarpeta d) => Armar(d).Pdf;

    /// <summary>
    /// El PDF y en qué hoja empieza cada sección («estados», «ingresos», «egresos», «pendientes»); también van en las
    /// palabras clave del PDF («carpeta-del-mes;estados=2;…») para que la pantalla salte a cada separador.
    /// </summary>
    public static CarpetaArmada Armar(DatosDeLaCarpeta d)
    {
        var marcas = new Dictionary<string, int>();
        var tramos = new List<object>();            // Action<IDocumentContainer> (hojas nuestras) o byte[] (un PDF del cliente)
        var hojas = new List<Action<IDocumentContainer>>();

        void Hoja(Action<PageDescriptor> pintar) => hojas.Add(c => c.Page(p =>
        {
            Pagina(p, d);
            pintar(p);
        }));

        void Cerrar()
        {
            if (hojas.Count > 0)
            {
                var copia = hojas.ToList();
                tramos.Add((Action<IDocumentContainer>)(c => copia.ForEach(h => h(c))));
                hojas.Clear();
            }
        }

        void Seccion(string clave)
        {
            Cerrar();
            marcas[clave] = tramos.Count;
        }

        void Archivo(ArchivoDeLaCarpeta a, string titulo, string detalle)
        {
            if (a.EsPdf)
            {
                if (PdfLegible(a.Contenido))
                {
                    Cerrar();
                    tramos.Add(a.Contenido);
                }
                else
                {
                    Hoja(p => Aviso(p, titulo, detalle, $"El PDF «{a.Nombre}» no se pudo integrar (protegido o dañado). Está completo en la bóveda."));
                }
            }
            else if (a.EsXml)
            {
                var f = FacturaParaImprimir.Leer(a.Contenido);
                Hoja(p => { if (f is null) Aviso(p, titulo, detalle, $"El XML «{a.Nombre}» no se pudo leer."); else Factura(p, f); });
            }
            else
            {
                Hoja(p => Imagen(p, titulo, detalle, a));
            }
        }

        var ingresos = d.Operaciones.Where(o => o.Sentido == SentidoDeOperacion.Entrada).OrderBy(o => o.Fecha).ToList();
        var egresos = d.Operaciones.Where(o => o.Sentido == SentidoDeOperacion.Salida).OrderBy(o => o.Fecha).ToList();
        var pendientes = d.Operaciones.Where(o => o.Factura == EstadoDePata.Pendiente || o.Transaccion == EstadoDePata.Pendiente
                                                  || o.Control == EstadoDePata.Pendiente).OrderBy(o => o.Fecha).ToList();

        Seccion("estados");
        Hoja(p => Separador(p, "ESTADOS DE CUENTA", ColorEstados, 0, d.EstadosDeCuenta.Count == 0
            ? "No se subió ningún estado de cuenta de este mes."
            : $"{d.EstadosDeCuenta.Count} estado(s) de cuenta del mes, tal como los mandó el banco."));
        foreach (var e in d.EstadosDeCuenta)
        {
            Archivo(e, "Estado de cuenta", e.Nombre);
        }

        foreach (var (titulo, color, lugar, lista) in new[] { ("INGRESOS", ColorIngresos, 1, ingresos), ("EGRESOS", ColorEgresos, 2, egresos) })
        {
            Seccion(titulo == "INGRESOS" ? "ingresos" : "egresos");
            Hoja(p => Separador(p, titulo, color, lugar, lista.Count == 0
                ? "Sin operaciones este mes."
                : $"{lista.Count} operación(es) del día {lista[0].Fecha.Day:00} al {lista[^1].Fecha.Day:00}, por {Dinero(lista.Sum(o => o.Importe ?? 0))}. " +
                  "Cada una: factura, ticket o comprobante y la ficha de su transacción."));
            foreach (var o in lista)
            {
                var detalle = $"{Dia(o.Fecha)} · {o.Contraparte ?? o.Descripcion} · {Dinero(o.Importe)}";
                if (o.FacturaArchivo is { } fa)
                {
                    Archivo(fa, "Factura", detalle);
                }

                if (o.ControlArchivo is { } ca && !Mismo(ca, o.FacturaArchivo))
                {
                    Archivo(ca, "Ticket o comprobante", detalle);
                }

                var capturaEnLaFicha = o.TransaccionArchivo is { EsPdf: false, EsXml: false } ta && !Mismo(ta, o.ControlArchivo) && !Mismo(ta, o.FacturaArchivo);
                Hoja(p => Ficha(p, o, titulo == "INGRESOS", capturaEnLaFicha ? o.TransaccionArchivo : null));
                if (o.TransaccionArchivo is { EsPdf: true } tp && !Mismo(tp, o.ControlArchivo) && !Mismo(tp, o.FacturaArchivo))
                {
                    Archivo(tp, "Comprobante de la transacción", detalle);
                }
            }
        }

        Seccion("pendientes");
        Hoja(p => Pendientes(p, pendientes));
        Cerrar();
        return Unir(d, secciones => c => c.Page(p =>
        {
            Pagina(p, d);
            Portada(p, d, ingresos, egresos, pendientes.Count, secciones);
        }), tramos, marcas);
    }

    // ------------------------------------------------------------------------------------------------ unir

    private static bool PdfLegible(byte[] pdf)
    {
        try
        {
            using var doc = PdfDocument.Open(pdf);
            return doc.NumberOfPages > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static byte[] Generar(Action<IDocumentContainer> hojas, DocumentMetadata? meta = null)
    {
        var doc = Document.Create(hojas);
        return (meta is null ? doc : doc.WithMetadata(meta)).GeneratePdf();
    }

    private static int Hojas(byte[] pdf)
    {
        using var doc = PdfDocument.Open(pdf);
        return doc.NumberOfPages;
    }

    private static readonly Action<IDocumentContainer> HojaEnLugarDeUnPdf = c => c.Page(p =>
    {
        p.Size(PageSizes.Letter);
        p.Margin(50);
        p.Content().AlignMiddle().AlignCenter().Text("Aquí va un PDF del cliente que no se pudo unir a la carpeta. Está completo en la bóveda.").FontColor(Gris);
    });

    /// <summary>
    /// Junta la portada (que ya sabe en qué hoja empieza cada sección), las hojas propias y los PDF del cliente en orden.
    /// Si qpdf no puede, la carpeta sale sin los PDF del cliente (una hoja que lo dice en el lugar de cada uno).
    /// </summary>
    private static CarpetaArmada Unir(DatosDeLaCarpeta d, Func<IReadOnlyDictionary<string, int>, Action<IDocumentContainer>> portada,
        List<object> tramos, Dictionary<string, int> marcas)
    {
        var partes = tramos.Select(t => t as byte[] ?? Generar((Action<IDocumentContainer>)t)).ToList();

        CarpetaArmada Con(List<byte[]> cuerpo)
        {
            var conteo = cuerpo.Select(Hojas).ToList();
            var secciones = marcas.ToDictionary(m => m.Key, m => 2 + conteo.Take(m.Value).Sum());   // la portada es la hoja 1
            var meta = new DocumentMetadata
            {
                Title = $"Carpeta {d.Cliente} {Meses[d.Mes - 1]} {d.Anio}",
                Keywords = "carpeta-del-mes;" + string.Join(";", secciones.Select(x => $"{x.Key}={x.Value}")),
                Creator = "Auxiliar contable",
            };
            var primera = Generar(portada(secciones), meta);
            var hojas = 1 + conteo.Sum();
            if (cuerpo.Count == 0)
            {
                return new CarpetaArmada(primera, secciones, hojas);
            }

            var dir = Path.Combine(Path.GetTempPath(), "carpeta-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var archivos = new List<string>();
                foreach (var (b, i) in new[] { primera }.Concat(cuerpo).Select((b, i) => (b, i)))
                {
                    var ruta = Path.Combine(dir, $"{i:0000}.pdf");
                    File.WriteAllBytes(ruta, b);
                    archivos.Add(ruta);
                }

                var salida = Path.Combine(dir, "carpeta.pdf");
                var op = DocumentOperation.LoadFile(archivos[0]);
                foreach (var a in archivos.Skip(1))
                {
                    op = op.MergeFile(a);
                }

                op.Save(salida);
                return new CarpetaArmada(File.ReadAllBytes(salida), secciones, hojas);
            }
            finally
            {
                try
                {
                    Directory.Delete(dir, recursive: true);
                }
                catch (IOException)
                {
                }
            }
        }

        try
        {
            return Con(partes);
        }
        catch (Exception) when (tramos.Any(t => t is byte[]))
        {
            var placeholder = Generar(HojaEnLugarDeUnPdf);
            return Con(tramos.Select((t, i) => t is byte[] ? placeholder : partes[i]).ToList());
        }
    }

    private static bool Mismo(ArchivoDeLaCarpeta? a, ArchivoDeLaCarpeta? b) => a is not null && b is not null && ReferenceEquals(a, b);

    // ------------------------------------------------------------------------------------------------ hojas

    private static void Pagina(PageDescriptor p, DatosDeLaCarpeta d)
    {
        p.Size(PageSizes.Letter);                       // 21.6 × 27.9 cm
        p.MarginVertical(36);
        p.MarginLeft(54);                               // el lado de las argollas
        p.MarginRight(36);
        p.DefaultTextStyle(x => x.FontSize(10).FontColor(Tinta));
        // Sin número de hoja: los PDF del cliente se unen después y la cuenta no saldría corrida.
        p.Footer().Text($"{d.Cliente} · {Meses[d.Mes - 1]} {d.Anio}").FontSize(7.5f).FontColor(Gris);
    }

    /// <summary>La portada: la banda del mes, el cliente, un resumen por sección y el contenido con la hoja de cada una.</summary>
    private static void Portada(PageDescriptor p, DatosDeLaCarpeta d, List<OperacionDeLaCarpeta> ingresos, List<OperacionDeLaCarpeta> egresos,
        int pendientes, IReadOnlyDictionary<string, int> secciones)
    {
        p.Content().Column(c =>
        {
            // La banda del mes, como la etiqueta del lomo.
            c.Item().CornerRadius(12).Background(Marino).PaddingVertical(34).PaddingHorizontal(30).Row(r =>
            {
                r.RelativeItem().Column(x =>
                {
                    x.Item().Text("CARPETA DEL MES").FontSize(10).LetterSpacing(0.3f).FontColor("#BFD3F2");
                    x.Item().PaddingTop(6).Text(Meses[d.Mes - 1].ToUpperInvariant()).FontSize(44).Bold().FontColor(Colors.White).LetterSpacing(0.04f);
                    x.Item().Text(d.Anio.ToString(Mx)).FontSize(26).FontColor("#DCE7F7");
                });
                r.ConstantItem(70).AlignMiddle().AlignRight().Column(x =>
                {
                    // Las pestañas de los separadores, en sus colores.
                    foreach (var color in new[] { ColorEstados, ColorIngresos, ColorEgresos, ColorPendientes })
                    {
                        x.Item().PaddingVertical(3).AlignRight().Width(44).Height(16).CornerRadius(4).Background(color);
                    }
                });
            });

            c.Item().PaddingTop(26).Text(d.Cliente.ToUpperInvariant()).FontSize(22).Bold().FontColor(Marino);
            c.Item().PaddingTop(2).Text("Estados de cuenta, ingresos y egresos del mes, ordenados del día 1 al último, cada uno con su factura, su ticket y su transacción.")
                .FontSize(10).FontColor(Gris);

            // Resumen: cuatro tarjetas.
            c.Item().PaddingTop(22).Table(t =>
            {
                t.ColumnsDefinition(cd =>
                {
                    cd.RelativeColumn();
                    cd.ConstantColumn(12);
                    cd.RelativeColumn();
                });
                void Tarjeta(string que, string color, string cifra, string detalle)
                {
                    t.Cell().PaddingBottom(12).Border(1.25f).BorderColor(color).CornerRadius(10).Column(x =>
                    {
                        x.Item().Background(color).CornerRadiusTopLeft(9).CornerRadiusTopRight(9).PaddingVertical(5).PaddingHorizontal(12)
                            .Text(que.ToUpperInvariant()).FontSize(8.5f).Bold().LetterSpacing(0.12f).FontColor(Colors.White);
                        x.Item().PaddingHorizontal(12).PaddingTop(8).Text(cifra).FontSize(24).Bold().FontColor(color);
                        x.Item().PaddingHorizontal(12).PaddingBottom(10).Text(detalle).FontSize(9).FontColor(Gris);
                    });
                }

                Tarjeta("Estados de cuenta", ColorEstados, d.EstadosDeCuenta.Count.ToString(Mx), d.EstadosDeCuenta.Count == 1 ? "estado de cuenta" : "estados de cuenta");
                t.Cell();
                Tarjeta("Ingresos", ColorIngresos, Dinero(ingresos.Sum(o => o.Importe ?? 0)), $"{ingresos.Count} cobro(s)");
                Tarjeta("Egresos", ColorEgresos, Dinero(egresos.Sum(o => o.Importe ?? 0)), $"{egresos.Count} pago(s)");
                t.Cell();
                Tarjeta("Pendientes", ColorPendientes, pendientes.ToString(Mx), pendientes == 0 ? "todo conciliado" : "operación(es) por completar");
            });

            // Contenido con la hoja de cada sección.
            c.Item().PaddingTop(10).Text("CONTENIDO").FontSize(9).Bold().LetterSpacing(0.2f).FontColor(Marino);
            c.Item().PaddingTop(4).Column(x =>
            {
                foreach (var (clave, nombre, color) in new[]
                         {
                             ("estados", "Estados de cuenta", ColorEstados), ("ingresos", "Ingresos", ColorIngresos),
                             ("egresos", "Egresos", ColorEgresos), ("pendientes", "Pendientes de conciliar", ColorPendientes),
                         })
                {
                    x.Item().BorderBottom(0.75f).BorderColor(Linea).PaddingVertical(6).Row(r =>
                    {
                        r.ConstantItem(8).Height(14).CornerRadius(2).Background(color);
                        r.RelativeItem().PaddingLeft(10).Text(nombre).FontSize(11);
                        r.ConstantItem(70).AlignRight().Text(secciones.TryGetValue(clave, out var h) ? $"hoja {h}" : "").FontSize(11).FontColor(Gris);
                    });
                }
            });

            c.Item().ExtendVertical().AlignBottom().Text(
                    $"Armada el {d.Generada.ToString("d 'de' MMMM 'de' yyyy, HH:mm", Mx)} con lo que había en la plataforma. " +
                    "Los documentos del cliente van tal cual; las facturas que solo tienen XML se resumen en una hoja de consulta.")
                .FontSize(8).FontColor(Gris);
        });
    }

    /// <summary>La hoja separadora, con su pestaña de color a la orilla, cada sección más abajo (como los separadores de cartulina).</summary>
    private static void Separador(PageDescriptor p, string titulo, string color, int lugar, string nota)
    {
        p.Content().Layers(l =>
        {
            l.PrimaryLayer().AlignMiddle().Column(c =>
            {
                c.Item().AlignCenter().Text(titulo).FontSize(40).Bold().FontColor(color).LetterSpacing(0.08f);
                c.Item().PaddingTop(12).AlignCenter().Width(380).Text(t => { t.AlignCenter(); t.Span(nota).FontSize(11).FontColor(Gris); });
            });
            l.Layer().PaddingTop(40 + lugar * 130).AlignRight().Width(26).Height(110).Background(color);
        });
    }

    private static void Aviso(PageDescriptor p, string titulo, string detalle, string mensaje)
    {
        p.Content().Column(c =>
        {
            Encabezado(c, titulo, detalle);
            c.Item().PaddingTop(160).AlignCenter().Text(mensaje).FontColor(Gris);
        });
    }

    private static void Encabezado(ColumnDescriptor c, string titulo, string detalle)
    {
        c.Item().Row(r =>
        {
            r.RelativeItem().Text(titulo.ToUpperInvariant()).FontSize(11).Bold().LetterSpacing(0.05f);
            r.RelativeItem().AlignRight().Text(detalle).FontSize(8.5f).FontColor(Gris);
        });
        c.Item().PaddingVertical(6).LineHorizontal(0.75f).LineColor(Linea);
    }

    private static void Imagen(PageDescriptor p, string titulo, string detalle, ArchivoDeLaCarpeta a)
    {
        var (imagen, ajustada) = ParaLaHoja(a);
        p.Content().Column(c =>
        {
            Encabezado(c, titulo, detalle);
            if (imagen is null)
            {
                c.Item().PaddingTop(160).AlignCenter().Text($"La imagen «{a.Nombre}» no se pudo poner en la hoja (formato no compatible o dañada). Está completa en la bóveda.").FontColor(Gris);
            }
            else
            {
                c.Item().ExtendVertical().AlignCenter().AlignMiddle().Image(imagen).FitArea();
                if (ajustada)
                {
                    c.Item().PaddingTop(4).AlignRight().Text(Ajustada).FontSize(7).FontColor(Gris);
                }
            }
        });
    }

    private const string Ajustada = "Imagen ajustada para impresión (orientación, contraste y nitidez). El original está intacto en la bóveda.";

    /// <summary>La imagen lista para la hoja (enderezada, contrastada, con nitidez) o null si no se puede leer.</summary>
    private static (Image? Imagen, bool Ajustada) ParaLaHoja(ArchivoDeLaCarpeta a)
    {
        if (MejoraDeImagen.Mejorar(a.Contenido) is { } m)
        {
            return (Image.FromBinaryData(m.Jpeg), m.Ajustada);
        }

        try
        {
            return (Image.FromBinaryData(a.Contenido), false);
        }
        catch (Exception)
        {
            return (null, false);
        }
    }

    private static void Factura(PageDescriptor p, FacturaParaImprimir f)
    {
        p.Content().Column(c =>
        {
            Encabezado(c, $"Factura (CFDI {f.Version}) · {f.TipoLegible}", $"{f.Serie}{f.Folio} · {f.Fecha}");
            c.Spacing(8);
            c.Item().Row(r =>
            {
                r.RelativeItem().Border(0.75f).BorderColor(Linea).Padding(8).Column(x =>
                {
                    x.Item().Text("EMISOR").FontSize(7.5f).FontColor(Gris);
                    x.Item().Text(f.EmisorNombre ?? "").Bold();
                    x.Item().Text($"RFC {f.EmisorRfc} · régimen {f.EmisorRegimen}").FontSize(9);
                });
                r.ConstantItem(8);
                r.RelativeItem().Border(0.75f).BorderColor(Linea).Padding(8).Column(x =>
                {
                    x.Item().Text("RECEPTOR").FontSize(7.5f).FontColor(Gris);
                    x.Item().Text(f.ReceptorNombre ?? "").Bold();
                    x.Item().Text($"RFC {f.ReceptorRfc} · uso {f.ReceptorUso}" + (f.ReceptorRegimen is null ? "" : $" · régimen {f.ReceptorRegimen}")).FontSize(9);
                });
            });
            c.Item().Text($"Forma de pago {f.FormaPago} · método {f.MetodoPago} · moneda {f.Moneda} · lugar de expedición {f.LugarExpedicion}").FontSize(9);
            c.Item().Table(t =>
            {
                t.ColumnsDefinition(cd =>
                {
                    cd.ConstantColumn(58);
                    cd.ConstantColumn(44);
                    cd.ConstantColumn(34);
                    cd.RelativeColumn();
                    cd.ConstantColumn(70);
                    cd.ConstantColumn(70);
                });
                foreach (var h in new[] { "Clave", "Cant.", "Unidad", "Descripción", "P. unitario", "Importe" })
                {
                    t.Cell().BorderBottom(0.75f).BorderColor(Linea).PaddingBottom(3).Text(h).FontSize(8).Bold();
                }

                foreach (var k in f.Conceptos)
                {
                    t.Cell().PaddingVertical(2).Text(k.Clave ?? "").FontSize(8);
                    t.Cell().PaddingVertical(2).Text(k.Cantidad ?? "").FontSize(8);
                    t.Cell().PaddingVertical(2).Text(k.Unidad ?? "").FontSize(8);
                    t.Cell().PaddingVertical(2).Text(k.Descripcion ?? "").FontSize(8);
                    t.Cell().PaddingVertical(2).AlignRight().Text(Monto(k.ValorUnitario)).FontSize(8);
                    t.Cell().PaddingVertical(2).AlignRight().Text(Monto(k.Importe)).FontSize(8);
                }
            });
            c.Item().AlignRight().Width(220).Column(x =>
            {
                void Total(string que, string? cuanto, bool fuerte = false)
                {
                    if (cuanto is null)
                    {
                        return;
                    }

                    x.Item().Row(r =>
                    {
                        r.RelativeItem().Text(que).FontSize(9);
                        var texto = r.ConstantItem(100).AlignRight().Text(Monto(cuanto)).FontSize(fuerte ? 11 : 9);
                        if (fuerte)
                        {
                            texto.Bold();
                        }
                    });
                }

                Total("Subtotal", f.SubTotal);
                Total("Descuento", f.Descuento);
                Total("Impuestos trasladados", f.Trasladados);
                Total("Impuestos retenidos", f.Retenidos);
                Total("Total", f.Total, fuerte: true);
            });
            c.Item().PaddingTop(10).Background(Fondo).Padding(8).Column(x =>
            {
                x.Item().Text($"Folio fiscal (UUID): {f.Uuid}").FontSize(9).Bold();
                x.Item().Text($"Timbrado {f.FechaTimbrado} · certificado SAT {f.CertificadoSat} · PAC {f.RfcProvCertif}").FontSize(8);
            });
            c.Item().Text("Hoja de consulta hecha con los datos del XML para el archivo físico; no es la representación impresa oficial. El comprobante fiscal es el XML, que está en la bóveda.")
                .FontSize(7.5f).FontColor(Gris);
        });
    }

    /// <summary>La ficha de la transacción: formato del despacho con la conciliación y, en medio, la captura original.</summary>
    private static void Ficha(PageDescriptor p, OperacionDeLaCarpeta o, bool ingreso, ArchivoDeLaCarpeta? captura)
    {
        var (imagen, ajustada) = captura is null ? (null, false) : ParaLaHoja(captura);

        p.Content().Column(c =>
        {
            c.Item().Row(r =>
            {
                r.ConstantItem(56).Height(56).Background(ingreso ? ColorIngresos : ColorEgresos).AlignMiddle().AlignCenter()
                    .Text(o.Fecha.Day.ToString("00", Mx)).FontSize(24).Bold().FontColor(Colors.White);
                r.RelativeItem().PaddingLeft(12).Column(x =>
                {
                    x.Item().Text("FICHA DE TRANSACCIÓN").FontSize(13).Bold().LetterSpacing(0.05f);
                    x.Item().Text("Formato del despacho para el archivo y la conciliación. No es un comprobante bancario.").FontSize(8).FontColor(Gris);
                    x.Item().PaddingTop(2).Text($"{(ingreso ? "Cobro" : "Pago")} del {Dia(o.Fecha)}").FontSize(10);
                });
                r.ConstantItem(120).AlignRight().AlignMiddle().Text(Dinero(o.Importe)).FontSize(15).Bold();
            });
            c.Item().PaddingVertical(8).LineHorizontal(0.75f).LineColor(Linea);
            c.Item().Table(t =>
            {
                t.ColumnsDefinition(cd =>
                {
                    cd.ConstantColumn(120);
                    cd.RelativeColumn();
                });
                void Dato(string que, string? valor)
                {
                    t.Cell().PaddingVertical(2).Text(que).FontSize(9).FontColor(Gris);
                    t.Cell().PaddingVertical(2).Text(string.IsNullOrWhiteSpace(valor) ? "—" : valor).FontSize(9);
                }

                Dato(ingreso ? "Cliente" : "Proveedor", o.Contraparte);
                Dato("Concepto", o.Descripcion);
                Dato("Forma", o.Forma switch
                {
                    FormaDeTransaccion.Banco => "Banco (transferencia, tarjeta o depósito)",
                    FormaDeTransaccion.Efectivo => "Efectivo",
                    FormaDeTransaccion.Credito => "A crédito (aún sin pagar)",
                    _ => null,
                });
                Dato("Referencia o folio", o.Referencia);
                Dato("Movimiento del banco", o.ClaveDeMovimiento is null ? null : $"{o.ClaveDeMovimiento}" + (o.TransaccionEnElEstadoDeCuenta ? " (en el estado de cuenta al inicio de la carpeta)" : ""));
            });
            c.Item().PaddingTop(8).Row(r =>
            {
                Pata(r, "Factura", o.Factura, o.Uuid, o.FacturaMotivo);
                r.ConstantItem(6);
                Pata(r, "Transacción", o.Transaccion, o.Referencia ?? o.ClaveDeMovimiento, o.TransaccionMotivo);
                r.ConstantItem(6);
                Pata(r, "Ticket / control", o.Control, o.ControlArchivo?.Nombre, o.ControlMotivo);
            });
            c.Item().PaddingTop(10).ExtendVertical().Border(0.75f).BorderColor(Linea).Padding(10).Column(x =>
            {
                x.Item().Text("CAPTURA ORIGINAL").FontSize(7.5f).FontColor(Gris);
                if (imagen is not null)
                {
                    x.Item().ExtendVertical().AlignCenter().AlignMiddle().Image(imagen).FitArea();
                    if (ajustada)
                    {
                        x.Item().PaddingTop(4).AlignRight().Text(Ajustada).FontSize(7).FontColor(Gris);
                    }
                }
                else
                {
                    var sin = captura is not null ? $"La captura «{captura.Nombre}» no se pudo poner en la hoja; está en la bóveda."
                        : o.TransaccionArchivo is { EsPdf: true } ? "El comprobante va en la hoja siguiente."
                        : o.TransaccionEnElEstadoDeCuenta ? "Se ve en el estado de cuenta, al inicio de la carpeta."
                        : o.Forma == FormaDeTransaccion.Efectivo ? "Pago en efectivo: sin captura bancaria."
                        : "No hay captura de esta transacción.";
                    x.Item().ExtendVertical().AlignCenter().AlignMiddle().Text(sin).FontColor(Gris);
                }
            });
        });
    }

    private static void Pata(RowDescriptor r, string que, EstadoDePata estado, string? dato, string? motivo)
    {
        var (marca, color, texto) = estado switch
        {
            EstadoDePata.Ligada => ("SÍ", ColorIngresos, dato ?? "Amarrada"),
            EstadoDePata.NoHay => ("NO HAY", ColorEgresos, motivo ?? "No hay"),
            _ => ("FALTA", ColorPendientes, "Pendiente"),
        };
        r.RelativeItem().Border(0.75f).BorderColor(Linea).Padding(6).Column(x =>
        {
            x.Item().Text(t =>
            {
                t.Span(que + " ").Bold().FontSize(9);
                t.Span(marca).FontColor(color).Bold().FontSize(8);
            });
            x.Item().Text(texto).FontSize(7.5f).FontColor(Gris);
        });
    }

    private static void Pendientes(PageDescriptor p, List<OperacionDeLaCarpeta> lista)
    {
        p.Content().Layers(l =>
        {
            l.Layer().PaddingTop(40 + 3 * 130).AlignRight().Width(26).Height(110).Background(ColorPendientes);
            l.PrimaryLayer().PaddingRight(34).Column(c =>
            {
                c.Item().Text("PENDIENTES DE CONCILIAR").FontSize(20).Bold().FontColor(ColorPendientes);
                c.Item().PaddingBottom(10).Text(lista.Count == 0
                    ? "Todo el mes tiene su factura, su transacción y su ticket (o se dijo que no hay)."
                    : "Operaciones a las que todavía les falta algo. Súbelo en la plataforma y la carpeta se vuelve a armar sola.").FontColor(Gris);
                if (lista.Count == 0)
                {
                    return;
                }

                c.Item().Table(t =>
                {
                    t.ColumnsDefinition(cd =>
                    {
                        cd.ConstantColumn(40);
                        cd.ConstantColumn(54);
                        cd.RelativeColumn();
                        cd.ConstantColumn(80);
                        cd.ConstantColumn(130);
                    });
                    foreach (var h in new[] { "Día", "Tipo", "Con quién / concepto", "Importe", "Le falta" })
                    {
                        t.Cell().BorderBottom(0.75f).BorderColor(Linea).PaddingBottom(3).Text(h).FontSize(8).Bold();
                    }

                    foreach (var o in lista)
                    {
                        var falta = new[]
                        {
                            o.Factura == EstadoDePata.Pendiente ? "factura" : null,
                            o.Transaccion == EstadoDePata.Pendiente ? "transacción" : null,
                            o.Control == EstadoDePata.Pendiente ? "ticket" : null,
                        }.Where(x => x != null);
                        t.Cell().PaddingVertical(2).Text(o.Fecha.Day.ToString("00", Mx)).FontSize(8.5f);
                        t.Cell().PaddingVertical(2).Text(o.Sentido == SentidoDeOperacion.Entrada ? "Ingreso" : "Egreso").FontSize(8.5f);
                        t.Cell().PaddingVertical(2).Text(o.Contraparte ?? o.Descripcion).FontSize(8.5f);
                        t.Cell().PaddingVertical(2).AlignRight().Text(Dinero(o.Importe)).FontSize(8.5f);
                        t.Cell().PaddingVertical(2).PaddingLeft(6).Text(string.Join(", ", falta)).FontSize(8.5f);
                    }
                });
            });
        });
    }

    // ------------------------------------------------------------------------------------------------ formato

    private static string Dinero(decimal? x) => x is null ? "" : x.Value.ToString("C2", Mx);

    private static string Monto(string? x) =>
        decimal.TryParse(x, NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d.ToString("N2", Mx) : x ?? "";

    private static string Dia(DateTime f) => $"{f.Day} de {Meses[f.Month - 1]}";

    private static string Mayuscula(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
