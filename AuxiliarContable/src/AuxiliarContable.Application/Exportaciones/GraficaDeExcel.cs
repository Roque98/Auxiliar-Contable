using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using A = DocumentFormat.OpenXml.Drawing;
using C = DocumentFormat.OpenXml.Drawing.Charts;
using S = DocumentFormat.OpenXml.Spreadsheet;
using Xdr = DocumentFormat.OpenXml.Drawing.Spreadsheet;

namespace AuxiliarContable.Exportaciones;

/// <summary>
/// Una gráfica nativa de Excel (pastel, columnas, barras o líneas) en una hoja ya armada: ClosedXML no hace gráficas, así
/// que se agrega con Open XML sobre el libro guardado. Las series apuntan a celdas del libro (si cambia un dato, cambia la
/// gráfica) y llevan sus valores en caché para verse igual antes de recalcular.
/// </summary>
internal static class GraficaDeExcel
{
    internal sealed record Serie(string Nombre, string? RefNombre, string RefValores, List<double> Valores);

    private static readonly string[] Colores = ["1F3A5F", "D9822B", "2E8B57", "8E44AD", "C0392B", "16A085", "7F8C8D", "F1C40F", "34495E", "E67E22"];

    public static byte[] Agregar(byte[] xlsx, string hoja, string tipo, string titulo, string refCategorias, List<string> categorias,
        IReadOnlyList<Serie> series, int filaDesde)
    {
        using var ms = new MemoryStream();
        ms.Write(xlsx, 0, xlsx.Length);
        using (var doc = SpreadsheetDocument.Open(ms, true))
        {
            var libro = doc.WorkbookPart!;
            var sheet = libro.Workbook.Sheets!.Elements<S.Sheet>().First(x => x.Name == hoja);
            var parte = (WorksheetPart)libro.GetPartById(sheet.Id!);
            var dibujos = parte.DrawingsPart ?? parte.AddNewPart<DrawingsPart>();
            if (dibujos.WorksheetDrawing is null)
            {
                dibujos.WorksheetDrawing = new Xdr.WorksheetDrawing();
                dibujos.WorksheetDrawing.AddNamespaceDeclaration("xdr", "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing");
                dibujos.WorksheetDrawing.AddNamespaceDeclaration("a", "http://schemas.openxmlformats.org/drawingml/2006/main");
                var ws = parte.Worksheet;
                if (!ws.Elements<S.Drawing>().Any())
                {
                    var drawing = new S.Drawing { Id = parte.GetIdOfPart(dibujos) };
                    // El orden del esquema: <drawing> va antes de legacyDrawing, tableParts y extLst.
                    var antes = ws.ChildElements.FirstOrDefault(e => e is S.LegacyDrawing or S.LegacyDrawingHeaderFooter or S.Picture
                        or S.OleObjects or S.Controls or S.WebPublishItems or S.TableParts or S.WorksheetExtensionList);
                    if (antes is null)
                    {
                        ws.Append(drawing);
                    }
                    else
                    {
                        ws.InsertBefore(drawing, antes);
                    }
                }
            }

            var grafica = dibujos.AddNewPart<ChartPart>();
            grafica.ChartSpace = Espacio(tipo, titulo, refCategorias, categorias, series);
            grafica.ChartSpace.Save();

            var id = (uint)(dibujos.WorksheetDrawing.Elements<Xdr.TwoCellAnchor>().Count() + 2);
            dibujos.WorksheetDrawing.Append(new Xdr.TwoCellAnchor(
                new Xdr.FromMarker(new Xdr.ColumnId("0"), new Xdr.ColumnOffset("0"), new Xdr.RowId(filaDesde.ToString(CultureInfo.InvariantCulture)), new Xdr.RowOffset("0")),
                new Xdr.ToMarker(new Xdr.ColumnId("6"), new Xdr.ColumnOffset("0"), new Xdr.RowId((filaDesde + 22).ToString(CultureInfo.InvariantCulture)), new Xdr.RowOffset("0")),
                new Xdr.GraphicFrame(
                    new Xdr.NonVisualGraphicFrameProperties(
                        new Xdr.NonVisualDrawingProperties { Id = id, Name = "Gráfica " + (id - 1) },
                        new Xdr.NonVisualGraphicFrameDrawingProperties()),
                    new Xdr.Transform(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = 0, Cy = 0 }),
                    new A.Graphic(new A.GraphicData(new C.ChartReference { Id = dibujos.GetIdOfPart(grafica) })
                        { Uri = "http://schemas.openxmlformats.org/drawingml/2006/chart" })) { Macro = "" },
                new Xdr.ClientData()));
            dibujos.WorksheetDrawing.Save();
            parte.Worksheet.Save();
        }

        return ms.ToArray();
    }

    private static C.ChartSpace Espacio(string tipo, string titulo, string refCategorias, List<string> categorias, IReadOnlyList<Serie> series)
    {
        var espacio = new C.ChartSpace();
        espacio.AddNamespaceDeclaration("c", "http://schemas.openxmlformats.org/drawingml/2006/chart");
        espacio.AddNamespaceDeclaration("a", "http://schemas.openxmlformats.org/drawingml/2006/main");
        espacio.AddNamespaceDeclaration("r", "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
        espacio.Append(new C.RoundedCorners { Val = false });

        var area = new C.PlotArea(new C.Layout());
        const uint EjeX = 48650112u, EjeY = 48672768u;
        if (tipo == "pastel")
        {
            var pastel = new C.PieChart(new C.VaryColors { Val = true });
            var s = series[0];
            var ser = new C.PieChartSeries(new C.Index { Val = 0 }, new C.Order { Val = 0 }, Texto(s));
            for (var i = 0; i < categorias.Count; i++)
            {
                ser.Append(new C.DataPoint(new C.Index { Val = (uint)i }, new C.Bubble3D { Val = false }, Relleno(Colores[i % Colores.Length])));
            }

            ser.Append(new C.DataLabels(
                new C.NumberingFormat { FormatCode = "0.0%", SourceLinked = false },
                new C.DataLabelPosition { Val = C.DataLabelPositionValues.BestFit },
                new C.ShowLegendKey { Val = false }, new C.ShowValue { Val = false }, new C.ShowCategoryName { Val = false },
                new C.ShowSeriesName { Val = false }, new C.ShowPercent { Val = true }, new C.ShowBubbleSize { Val = false },
                new C.ShowLeaderLines { Val = true }));
            ser.Append(Categorias(refCategorias, categorias), Valores(s));
            pastel.Append(ser, new C.FirstSliceAngle { Val = 0 });
            area.Append(pastel);
        }
        else
        {
            OpenXmlCompositeElement grafica = tipo == "lineas"
                ? new C.LineChart(new C.Grouping { Val = C.GroupingValues.Standard }, new C.VaryColors { Val = false })
                : new C.BarChart(new C.BarDirection { Val = tipo == "barras" ? C.BarDirectionValues.Bar : C.BarDirectionValues.Column },
                    new C.BarGrouping { Val = C.BarGroupingValues.Clustered }, new C.VaryColors { Val = false });
            for (var i = 0; i < series.Count; i++)
            {
                var s = series[i];
                if (tipo == "lineas")
                {
                    grafica.Append(new C.LineChartSeries(new C.Index { Val = (uint)i }, new C.Order { Val = (uint)i }, Texto(s),
                        new C.ChartShapeProperties(new A.Outline(new A.SolidFill(new A.RgbColorModelHex { Val = Colores[i % Colores.Length] })) { Width = 28575 }),
                        new C.Marker(new C.Symbol { Val = C.MarkerStyleValues.Circle }),
                        Categorias(refCategorias, categorias), Valores(s), new C.Smooth { Val = false }));
                }
                else
                {
                    grafica.Append(new C.BarChartSeries(new C.Index { Val = (uint)i }, new C.Order { Val = (uint)i }, Texto(s),
                        Relleno(Colores[i % Colores.Length]), new C.InvertIfNegative { Val = false },
                        Categorias(refCategorias, categorias), Valores(s)));
                }
            }

            if (tipo == "lineas")
            {
                grafica.Append(new C.ShowMarker { Val = true });
            }
            else
            {
                grafica.Append(new C.GapWidth { Val = 80 });
            }

            grafica.Append(new C.AxisId { Val = EjeX }, new C.AxisId { Val = EjeY });
            area.Append(grafica);
            area.Append(new C.CategoryAxis(
                new C.AxisId { Val = EjeX }, new C.Scaling(new C.Orientation { Val = tipo == "barras" ? C.OrientationValues.MaxMin : C.OrientationValues.MinMax }),
                new C.Delete { Val = false }, new C.AxisPosition { Val = tipo == "barras" ? C.AxisPositionValues.Left : C.AxisPositionValues.Bottom },
                new C.NumberingFormat { FormatCode = "General", SourceLinked = false },
                new C.MajorTickMark { Val = C.TickMarkValues.None }, new C.MinorTickMark { Val = C.TickMarkValues.None },
                new C.TickLabelPosition { Val = C.TickLabelPositionValues.NextTo },
                new C.CrossingAxis { Val = EjeY }, new C.Crosses { Val = C.CrossesValues.AutoZero },
                new C.AutoLabeled { Val = true }, new C.LabelAlignment { Val = C.LabelAlignmentValues.Center },
                new C.LabelOffset { Val = 100 }, new C.NoMultiLevelLabels { Val = false }));
            area.Append(new C.ValueAxis(
                new C.AxisId { Val = EjeY }, new C.Scaling(new C.Orientation { Val = C.OrientationValues.MinMax }),
                new C.Delete { Val = false }, new C.AxisPosition { Val = tipo == "barras" ? C.AxisPositionValues.Bottom : C.AxisPositionValues.Left },
                new C.MajorGridlines(new C.ChartShapeProperties(new A.Outline(new A.SolidFill(new A.RgbColorModelHex { Val = "D9D9D9" })))),
                new C.NumberingFormat { FormatCode = "$#,##0", SourceLinked = false },
                new C.MajorTickMark { Val = C.TickMarkValues.None }, new C.MinorTickMark { Val = C.TickMarkValues.None },
                new C.TickLabelPosition { Val = C.TickLabelPositionValues.NextTo },
                new C.CrossingAxis { Val = EjeX }, new C.Crosses { Val = C.CrossesValues.AutoZero },
                new C.CrossBetween { Val = C.CrossBetweenValues.Between }));
        }

        var chart = new C.Chart(
            new C.Title(
                new C.ChartText(new C.RichText(new A.BodyProperties(), new A.ListStyle(),
                    new A.Paragraph(new A.ParagraphProperties(new A.DefaultRunProperties { FontSize = 1300, Bold = true }),
                        new A.Run(new A.RunProperties { Language = "es-MX", FontSize = 1300, Bold = true }, new A.Text(titulo))))),
                new C.Overlay { Val = false }),
            new C.AutoTitleDeleted { Val = false },
            area,
            new C.Legend(new C.LegendPosition { Val = tipo == "pastel" ? C.LegendPositionValues.Right : C.LegendPositionValues.Bottom },
                new C.Overlay { Val = false }),
            new C.PlotVisibleOnly { Val = true },
            new C.DisplayBlanksAs { Val = C.DisplayBlanksAsValues.Gap });
        espacio.Append(chart);
        return espacio;
    }

    private static C.SeriesText Texto(Serie s) => s.RefNombre is { } r
        ? new C.SeriesText(new C.StringReference(new C.Formula(r), new C.StringCache(new C.PointCount { Val = 1 },
            new C.StringPoint(new C.NumericValue(s.Nombre)) { Index = 0 })))
        : new C.SeriesText(new C.NumericValue(s.Nombre));

    private static C.ChartShapeProperties Relleno(string color) =>
        new(new A.SolidFill(new A.RgbColorModelHex { Val = color }));

    private static C.CategoryAxisData Categorias(string referencia, List<string> nombres)
    {
        var cache = new C.StringCache(new C.PointCount { Val = (uint)nombres.Count });
        for (var i = 0; i < nombres.Count; i++)
        {
            cache.Append(new C.StringPoint(new C.NumericValue(nombres[i])) { Index = (uint)i });
        }

        return new C.CategoryAxisData(new C.StringReference(new C.Formula(referencia), cache));
    }

    private static C.Values Valores(Serie s)
    {
        var cache = new C.NumberingCache(new C.FormatCode("General"), new C.PointCount { Val = (uint)s.Valores.Count });
        for (var i = 0; i < s.Valores.Count; i++)
        {
            cache.Append(new C.NumericPoint(new C.NumericValue(s.Valores[i].ToString("0.####", CultureInfo.InvariantCulture))) { Index = (uint)i });
        }

        return new C.Values(new C.NumberReference(new C.Formula(s.RefValores), cache));
    }
}
