using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using S = DocumentFormat.OpenXml.Spreadsheet;

namespace AuxiliarContable.Exportaciones;

/// <summary>
/// Guarda en el archivo el resultado de cada fórmula junto a la fórmula (3-dic-2026: ClosedXML calcula, pero al guardar
/// deja la fórmula sola; Excel en la computadora la recalcula al abrir, pero el celular —WhatsApp, la vista previa,
/// Google Sheets en el teléfono— no calcula y las hojas del ISN y del IMSS se veían vacías). Además pide a Excel
/// recalcular todo al abrir, por si el contador cambia algo.
/// </summary>
public static class ValoresDeFormulas
{
    /// <summary>Los valores ya calculados de las fórmulas del libro, por hoja y celda («B12»).</summary>
    public static Dictionary<(string Hoja, string Celda), XLCellValue> Tomar(IXLWorkbook libro)
    {
        var valores = new Dictionary<(string, string), XLCellValue>();
        foreach (var hoja in libro.Worksheets)
        {
            foreach (var celda in hoja.CellsUsed(c => c.HasFormula))
            {
                valores[(hoja.Name, celda.Address.ToString()!)] = celda.CachedValue;
            }
        }

        return valores;
    }

    public static byte[] Escribir(byte[] xlsx, Dictionary<(string Hoja, string Celda), XLCellValue> valores)
    {
        if (valores.Count == 0)
        {
            return xlsx;
        }

        using var ms = new MemoryStream();
        ms.Write(xlsx, 0, xlsx.Length);
        using (var doc = SpreadsheetDocument.Open(ms, true))
        {
            var libro = doc.WorkbookPart!;
            foreach (var sheet in libro.Workbook.Sheets!.Elements<S.Sheet>())
            {
                var parte = (WorksheetPart)libro.GetPartById(sheet.Id!);
                var nombre = sheet.Name!.Value!;
                foreach (var c in parte.Worksheet.Descendants<S.Cell>().Where(c => c.CellFormula is not null && c.CellReference is not null))
                {
                    if (!valores.TryGetValue((nombre, c.CellReference!.Value!), out var v))
                    {
                        continue;
                    }

                    switch (v.Type)
                    {
                        case XLDataType.Number:
                            c.DataType = null;
                            c.CellValue = new S.CellValue(v.GetNumber().ToString("R", CultureInfo.InvariantCulture));
                            break;
                        case XLDataType.Text:
                            c.DataType = S.CellValues.String;
                            c.CellValue = new S.CellValue(v.GetText());
                            break;
                        case XLDataType.Boolean:
                            c.DataType = S.CellValues.Boolean;
                            c.CellValue = new S.CellValue(v.GetBoolean() ? "1" : "0");
                            break;
                        case XLDataType.DateTime:
                            c.DataType = null;
                            c.CellValue = new S.CellValue(v.GetDateTime().ToOADate().ToString("R", CultureInfo.InvariantCulture));
                            break;
                    }
                }

                parte.Worksheet.Save();
            }

            // Excel recalcula todo al abrir: los valores guardados son para quien no calcula (el celular).
            var calc = libro.Workbook.CalculationProperties ??= new S.CalculationProperties();
            calc.FullCalculationOnLoad = true;
            libro.Workbook.Save();
        }

        return ms.ToArray();
    }
}
