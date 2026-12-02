using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AuxiliarContable.MotorFiscal;
using ClosedXML.Excel;

namespace AuxiliarContable.Exportaciones;

/// <summary>
/// El respaldo del mes del despacho: un Excel formulado de principio a fin, como un papel de trabajo. Las pólizas llevan
/// sus cifras; los auxiliares leen cada movimiento de la hoja de pólizas (fórmulas, no copias); la balanza lee los
/// totales de los auxiliares. Si alguien corrige una cifra de una póliza, se recalcula todo lo que depende de ella.
/// El libro se calcula antes de entregarlo: si una fórmula da error, no sale.
/// </summary>
public static class RespaldoDelMes
{
    public const string Moneda = "#,##0.00;[Red]-#,##0.00;\"-\"";
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    private static readonly string[] Meses =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    /// <param name="SaldoInicial">Al cierre del mes anterior, deudor positivo (apertura y meses anteriores).</param>
    /// <param name="Naturaleza">«D» deudora o «A» acreedora (del código agrupador).</param>
    public sealed record CuentaInicial(string Cuenta, string Nombre, decimal SaldoInicial, string Naturaleza);

    public sealed record Datos(string Cliente, string? Rfc, int Anio, int Mes, IReadOnlyList<PolizaContable> Polizas,
        IReadOnlyList<CuentaInicial> Cuentas, IReadOnlyList<string> Avisos);

    /// <summary>El .xlsx. Lanza <see cref="InvalidOperationException"/> si alguna fórmula da error al calcular.</summary>
    public static byte[] Armar(Datos d)
    {
        using var libro = new XLWorkbook();
        var indice = libro.Worksheets.Add("Índice");
        var polizas = libro.Worksheets.Add("Pólizas");
        var auxiliares = libro.Worksheets.Add("Auxiliares");
        var balanza = libro.Worksheets.Add("Balanza");

        var (movimientos, cuadreDePolizas) = HojaDePolizas(polizas, d);
        var totales = HojaDeAuxiliares(auxiliares, d, movimientos);
        var cuadreDeBalanza = HojaDeBalanza(balanza, d, totales);
        Indice(indice, d, cuadreDePolizas, cuadreDeBalanza);

        libro.RecalculateAllFormulas();
        var errores = libro.Worksheets.SelectMany(h => h.CellsUsed(c => c.HasFormula))
            .Where(c => c.CachedValue.IsError).Select(c => $"{c.Worksheet.Name}!{c.Address}: {c.FormulaA1}").ToList();
        if (errores.Count > 0)
        {
            throw new InvalidOperationException("El respaldo tiene fórmulas con error: " + string.Join("; ", errores.Take(5)));
        }

        using var ms = new MemoryStream();
        libro.SaveAs(ms);
        return ms.ToArray();
    }

    public static string Periodo(int anio, int mes) => $"{Meses[mes - 1]} de {anio}";

    // ------------------------------------------------------------------------------------------------ pólizas

    /// <summary>Un renglón de movimiento en la hoja de pólizas: dónde quedó, para que el auxiliar lo lea.</summary>
    private sealed record Renglon(string Cuenta, int Fila, string Poliza, string Fecha);

    /// <returns>Los renglones de movimiento y la celda que dice si todas las pólizas cuadran.</returns>
    private static (List<Renglon> Renglones, string Cuadre) HojaDePolizas(IXLWorksheet h, Datos d)
    {
        Encabezado(h, "Pólizas", d, 8);
        h.Cell(4, 1).Value = "Cada póliza con sus movimientos y sus «sumas iguales» (fórmulas). Los auxiliares y la balanza leen de aquí.";
        string[] cols = ["Póliza", "Fecha", "Cuenta", "Nombre de la cuenta", "Concepto", "Cargos", "Abonos", "Comprobación"];
        Titulos(h, 6, cols);
        var fila = 7;
        var renglones = new List<Renglon>();
        var filasDeSumas = new List<int>();
        foreach (var p in d.Polizas.OrderBy(p => OrdenDeTipo(p.Tipo)).ThenBy(p => p.Numero).ThenBy(p => p.Fecha, StringComparer.Ordinal))
        {
            var nombre = $"{p.Tipo} {p.Numero}";
            var fecha = Fecha(p.Fecha);
            h.Cell(fila, 1).Value = nombre;
            h.Cell(fila, 2).Value = fecha;
            h.Cell(fila, 5).Value = p.Concepto;
            h.Range(fila, 1, fila, 8).Style.Font.Bold = true;
            h.Range(fila, 1, fila, 8).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3FA");
            fila++;
            var primera = fila;
            foreach (var m in p.Movimientos.Where(m => m.Cuenta.Length > 0))
            {
                h.Cell(fila, 3).SetValue(m.Cuenta);
                h.Cell(fila, 4).Value = m.Nombre;
                h.Cell(fila, 5).Value = m.Texto;
                h.Cell(fila, 6).Value = m.Debe;
                h.Cell(fila, 7).Value = m.Haber;
                renglones.Add(new Renglon(m.Cuenta, fila, nombre, fecha));
                fila++;
            }

            var ultima = Math.Max(primera, fila - 1);
            h.Cell(fila, 5).Value = "Sumas iguales";
            h.Cell(fila, 6).FormulaA1 = $"SUM(F{primera}:F{ultima})";
            h.Cell(fila, 7).FormulaA1 = $"SUM(G{primera}:G{ultima})";
            h.Cell(fila, 8).FormulaA1 = $"IF(ROUND(F{fila}-G{fila},2)=0,\"Cuadra\",\"NO CUADRA\")";
            h.Range(fila, 5, fila, 8).Style.Font.Bold = true;
            h.Range(fila, 6, fila, 7).Style.Border.TopBorder = XLBorderStyleValues.Thin;
            filasDeSumas.Add(fila);
            fila += 2;
        }

        h.Cell(fila, 5).Value = "Total de las pólizas del mes";
        h.Cell(fila, 6).FormulaA1 = filasDeSumas.Count == 0 ? "0" : "SUM(" + string.Join(",", filasDeSumas.Select(f => $"F{f}")) + ")";
        h.Cell(fila, 7).FormulaA1 = filasDeSumas.Count == 0 ? "0" : "SUM(" + string.Join(",", filasDeSumas.Select(f => $"G{f}")) + ")";
        h.Cell(fila, 8).FormulaA1 = $"IF(ROUND(F{fila}-G{fila},2)=0,\"Cuadra\",\"NO CUADRA\")";
        h.Range(fila, 5, fila, 8).Style.Font.Bold = true;
        h.Range(7, 6, fila, 7).Style.NumberFormat.Format = Moneda;
        Anchos(h, [14, 11, 12, 34, 50, 15, 15, 14]);
        h.SheetView.FreezeRows(6);
        return (renglones, $"'Pólizas'!H{fila}");
    }

    private static int OrdenDeTipo(string tipo) => tipo switch { "Ingresos" => 0, "Egresos" => 1, "Diario" => 2, _ => 3 };

    // ------------------------------------------------------------------------------------------------ auxiliares

    /// <summary>Dónde quedaron los totales del auxiliar de cada cuenta (fila de «totales del mes»).</summary>
    private sealed record TotalesDeCuenta(CuentaInicial Cuenta, int Fila);

    private static List<TotalesDeCuenta> HojaDeAuxiliares(IXLWorksheet h, Datos d, List<Renglon> renglones)
    {
        Encabezado(h, "Auxiliares", d, 7);
        h.Cell(4, 1).Value = "Cada cuenta: su saldo inicial, cada movimiento del mes (leído de la hoja de pólizas) y su saldo, según su naturaleza.";
        Titulos(h, 6, ["Fecha", "Póliza", "Concepto", "Cargos", "Abonos", "Saldo", "Naturaleza"]);
        var fila = 7;
        var totales = new List<TotalesDeCuenta>();
        foreach (var c in Cuentas(d, renglones))
        {
            var deudora = c.Naturaleza != "A";
            h.Cell(fila, 1).SetValue($"{c.Cuenta} {c.Nombre}");
            h.Range(fila, 1, fila, 7).Style.Font.Bold = true;
            h.Range(fila, 1, fila, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3FA");
            h.Cell(fila, 7).Value = deudora ? "Deudora" : "Acreedora";
            fila++;
            var filaInicial = fila;
            h.Cell(fila, 3).Value = "Saldo inicial";
            h.Cell(fila, 6).Value = deudora ? c.SaldoInicial : -c.SaldoInicial;
            fila++;
            var primera = fila;
            foreach (var r in renglones.Where(r => r.Cuenta == c.Cuenta))
            {
                h.Cell(fila, 1).Value = r.Fecha;
                h.Cell(fila, 2).Value = r.Poliza;
                h.Cell(fila, 3).FormulaA1 = $"'Pólizas'!E{r.Fila}";
                h.Cell(fila, 4).FormulaA1 = $"'Pólizas'!F{r.Fila}";
                h.Cell(fila, 5).FormulaA1 = $"'Pólizas'!G{r.Fila}";
                h.Cell(fila, 6).FormulaA1 = deudora ? $"F{fila - 1}+D{fila}-E{fila}" : $"F{fila - 1}-D{fila}+E{fila}";
                fila++;
            }

            var ultima = fila - 1;
            h.Cell(fila, 3).Value = "Totales del mes y saldo final";
            h.Cell(fila, 4).FormulaA1 = ultima >= primera ? $"SUM(D{primera}:D{ultima})" : "0";
            h.Cell(fila, 5).FormulaA1 = ultima >= primera ? $"SUM(E{primera}:E{ultima})" : "0";
            h.Cell(fila, 6).FormulaA1 = deudora ? $"F{filaInicial}+D{fila}-E{fila}" : $"F{filaInicial}-D{fila}+E{fila}";
            h.Range(fila, 3, fila, 6).Style.Font.Bold = true;
            h.Range(fila, 4, fila, 6).Style.Border.TopBorder = XLBorderStyleValues.Thin;
            totales.Add(new TotalesDeCuenta(c, fila));
            fila += 2;
        }

        h.Range(7, 4, Math.Max(7, fila), 6).Style.NumberFormat.Format = Moneda;
        Anchos(h, [11, 14, 50, 15, 15, 16, 12]);
        h.SheetView.FreezeRows(6);
        return totales;
    }

    /// <summary>Las cuentas con saldo inicial o con movimientos en el mes, en orden.</summary>
    private static List<CuentaInicial> Cuentas(Datos d, List<Renglon> renglones)
    {
        var porCuenta = d.Cuentas.ToDictionary(c => c.Cuenta, StringComparer.Ordinal);
        foreach (var r in renglones.Where(r => !porCuenta.ContainsKey(r.Cuenta)))
        {
            var mov = d.Polizas.SelectMany(p => p.Movimientos).First(m => m.Cuenta == r.Cuenta);
            porCuenta[r.Cuenta] = new CuentaInicial(r.Cuenta, mov.Nombre, 0, r.Cuenta.Length > 0 && r.Cuenta[0] is '1' or '5' or '6' ? "D" : "A");
        }

        return porCuenta.Values.Where(c => c.SaldoInicial != 0 || renglones.Any(r => r.Cuenta == c.Cuenta))
            .OrderBy(c => c.Cuenta, StringComparer.Ordinal).ToList();
    }

    // ------------------------------------------------------------------------------------------------ balanza

    /// <returns>La celda que dice si la balanza cuadra.</returns>
    private static string HojaDeBalanza(IXLWorksheet h, Datos d, List<TotalesDeCuenta> totales)
    {
        Encabezado(h, "Balanza de comprobación", d, 8);
        h.Cell(4, 1).Value = "Saldos iniciales, cargos y abonos del mes (de los auxiliares) y saldos finales. Las sumas deben ser iguales.";
        Titulos(h, 6, ["Cuenta", "Nombre", "Saldo inicial deudor", "Saldo inicial acreedor", "Cargos", "Abonos", "Saldo final deudor", "Saldo final acreedor"]);
        var fila = 7;
        foreach (var t in totales)
        {
            var c = t.Cuenta;
            h.Cell(fila, 1).SetValue(c.Cuenta);
            h.Cell(fila, 2).Value = c.Nombre;
            h.Cell(fila, 3).Value = Math.Max(c.SaldoInicial, 0);
            h.Cell(fila, 4).Value = Math.Max(-c.SaldoInicial, 0);
            h.Cell(fila, 5).FormulaA1 = $"Auxiliares!D{t.Fila}";
            h.Cell(fila, 6).FormulaA1 = $"Auxiliares!E{t.Fila}";
            h.Cell(fila, 7).FormulaA1 = $"MAX(C{fila}-D{fila}+E{fila}-F{fila},0)";
            h.Cell(fila, 8).FormulaA1 = $"MAX(-(C{fila}-D{fila}+E{fila}-F{fila}),0)";
            fila++;
        }

        var ultima = fila - 1;
        h.Cell(fila, 2).Value = "Sumas";
        foreach (var col in "CDEFGH")
        {
            h.Cell(fila, col - 'A' + 1).FormulaA1 = ultima >= 7 ? $"SUM({col}7:{col}{ultima})" : "0";
        }

        h.Range(fila, 2, fila, 8).Style.Font.Bold = true;
        h.Range(fila, 3, fila, 8).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        var cuadre = fila + 1;
        h.Cell(cuadre, 2).Value = "¿Sumas iguales?";
        h.Cell(cuadre, 3).FormulaA1 =
            $"IF(AND(ROUND(C{fila}-D{fila},2)=0,ROUND(E{fila}-F{fila},2)=0,ROUND(G{fila}-H{fila},2)=0),\"Cuadra\",\"NO CUADRA\")";
        h.Cell(cuadre, 3).Style.Font.Bold = true;
        h.Range(7, 3, fila, 8).Style.NumberFormat.Format = Moneda;
        Anchos(h, [12, 40, 16, 16, 15, 15, 16, 16]);
        h.SheetView.FreezeRows(6);
        return $"Balanza!C{cuadre}";
    }

    // ------------------------------------------------------------------------------------------------ índice

    private static void Indice(IXLWorksheet h, Datos d, string cuadreDePolizas, string cuadreDeBalanza)
    {
        Encabezado(h, "Respaldo del mes", d, 3);
        h.Cell(4, 1).Value = "Todo está ligado con fórmulas: si corriges una cifra de una póliza, se recalculan su auxiliar y la balanza.";
        Titulos(h, 6, ["Hoja", "Qué tiene", "Comprobación"]);
        (string Hoja, string Que, string? Formula)[] hojas =
        [
            ("Pólizas", $"{d.Polizas.Count} póliza(s) del mes, cada una con sus sumas iguales", cuadreDePolizas),
            ("Auxiliares", "Cada cuenta: saldo inicial, movimientos y saldo final", null),
            ("Balanza", "Balanza de comprobación del mes", cuadreDeBalanza),
        ];
        var fila = 7;
        foreach (var (hoja, que, formula) in hojas)
        {
            h.Cell(fila, 1).Value = hoja;
            h.Cell(fila, 1).SetHyperlink(new XLHyperlink($"'{hoja}'!A1"));
            h.Cell(fila, 1).Style.Font.FontColor = XLColor.FromHtml("#1D4ED8");
            h.Cell(fila, 1).Style.Font.Underline = XLFontUnderlineValues.Single;
            h.Cell(fila, 2).Value = que;
            if (formula is not null)
            {
                h.Cell(fila, 3).FormulaA1 = formula;
            }

            fila++;
        }

        if (d.Avisos.Count > 0)
        {
            fila++;
            h.Cell(fila++, 1).Value = "Avisos";
            h.Cell(fila - 1, 1).Style.Font.Bold = true;
            foreach (var a in d.Avisos)
            {
                h.Cell(fila++, 1).Value = "• " + a;
            }
        }

        Anchos(h, [16, 60, 16]);
    }

    // ------------------------------------------------------------------------------------------------ ayudas

    private static void Encabezado(IXLWorksheet h, string titulo, Datos d, int columnas)
    {
        h.Cell(1, 1).Value = d.Cliente + (string.IsNullOrWhiteSpace(d.Rfc) ? "" : $" · RFC {d.Rfc}");
        h.Cell(2, 1).Value = $"{titulo} · {Periodo(d.Anio, d.Mes)}";
        h.Cell(1, 1).Style.Font.FontSize = 12;
        h.Cell(2, 1).Style.Font.FontSize = 14;
        h.Range(1, 1, 2, columnas).Style.Font.Bold = true;
        h.Range(1, 1, 2, columnas).Style.Font.FontColor = XLColor.FromHtml("#14213D");
        h.Cell(4, 1).Style.Font.Italic = true;
        h.Cell(4, 1).Style.Font.FontColor = XLColor.FromHtml("#3B5B85");
    }

    private static void Titulos(IXLWorksheet h, int fila, IReadOnlyList<string> titulos)
    {
        for (var i = 0; i < titulos.Count; i++)
        {
            h.Cell(fila, i + 1).Value = titulos[i];
        }

        var r = h.Range(fila, 1, fila, titulos.Count);
        r.Style.Font.Bold = true;
        r.Style.Font.FontColor = XLColor.White;
        r.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A5F");
        r.Style.Alignment.WrapText = true;
    }

    private static void Anchos(IXLWorksheet h, IReadOnlyList<double> anchos)
    {
        for (var i = 0; i < anchos.Count; i++)
        {
            h.Column(i + 1).Width = anchos[i];
        }
    }

    private static string Fecha(string f) =>
        DateOnly.TryParseExact(f.Length >= 10 ? f[..10] : f, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var x)
            ? x.ToString("dd/MM/yyyy", Mx) : f;
}
