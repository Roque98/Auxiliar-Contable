using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AuxiliarContable.Concentrado;
using AuxiliarContable.MiNegocio;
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

    /// <param name="Notas">Las notas a los estados financieros (texto y sus tablas), si las hay.</param>
    /// <param name="Conciliacion">La conciliación bancaria guardada del mes, si la hay.</param>
    /// <param name="PapelDeImpuestos">El papel de trabajo del ISR y el IVA que arma el motor (.xlsx con sus fórmulas y fundamento).</param>
    /// <param name="Diot">La DIOT del mes.</param>
    public sealed record Datos(string Cliente, string? Rfc, int Anio, int Mes, IReadOnlyList<PolizaContable> Polizas,
        IReadOnlyList<CuentaInicial> Cuentas, IReadOnlyList<string> Avisos, IReadOnlyList<NotaDto>? Notas = null,
        ResultadoDeConciliacion? Conciliacion = null, byte[]? PapelDeImpuestos = null, DiotDelMotor? Diot = null);

    /// <summary>El .xlsx. Lanza <see cref="InvalidOperationException"/> si alguna fórmula da error al calcular.</summary>
    public static byte[] Armar(Datos d)
    {
        using var libro = new XLWorkbook();
        var indice = libro.Worksheets.Add("Índice");
        var polizas = libro.Worksheets.Add("Pólizas");
        var auxiliares = libro.Worksheets.Add("Auxiliares");
        var balanza = libro.Worksheets.Add("Balanza");
        var estados = libro.Worksheets.Add("Estados financieros");
        var notas = d.Notas is { Count: > 0 } ? libro.Worksheets.Add("Notas") : null;
        var bancos = d.Conciliacion is { Cuentas.Count: > 0 } ? libro.Worksheets.Add("Conciliación bancaria") : null;

        var (movimientos, cuadreDePolizas) = HojaDePolizas(polizas, d);
        var totales = HojaDeAuxiliares(auxiliares, d, movimientos);
        var (cuadreDeBalanza, filasDeBalanza) = HojaDeBalanza(balanza, d, totales);
        var cuadreDeEstados = HojaDeEstados(estados, d, filasDeBalanza);
        if (notas is not null)
        {
            HojaDeNotas(notas, d);
        }

        var cuadreDeBancos = bancos is null ? null : HojaDeBancos(bancos, d, filasDeBalanza);
        string? cuadreDeDiot = null;
        if (d.Diot is { Renglones.Count: > 0 })
        {
            cuadreDeDiot = HojaDeDiot(libro.Worksheets.Add("DIOT"), d);
        }

        var propias = libro.Worksheets.Select(w => w.Name).ToHashSet();
        var deImpuestos = CopiarPapelDeImpuestos(libro, d.PapelDeImpuestos);
        Indice(indice, d, cuadreDePolizas, cuadreDeBalanza, cuadreDeEstados, notas is not null, cuadreDeBancos, cuadreDeDiot, deImpuestos);

        libro.RecalculateAllFormulas();
        // Lo que arma el motor ya viene revisado (y puede usar funciones que aquí no se calculan): se revisa lo propio
        var errores = libro.Worksheets.Where(h => propias.Contains(h.Name)).SelectMany(h => h.CellsUsed(c => c.HasFormula))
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

    /// <summary>Una cuenta en la balanza: su fila y el renglón de los estados financieros donde va.</summary>
    private sealed record FilaDeBalanza(string Cuenta, int Fila, string VaEn);

    /// <returns>La celda que dice si la balanza cuadra y la fila de cada cuenta.</returns>
    private static (string Cuadre, List<FilaDeBalanza> Filas) HojaDeBalanza(IXLWorksheet h, Datos d, List<TotalesDeCuenta> totales)
    {
        Encabezado(h, "Balanza de comprobación", d, 9);
        h.Cell(4, 1).Value = "Saldos iniciales, cargos y abonos del mes (de los auxiliares) y saldos finales. Las sumas deben ser iguales. "
                             + "Las cuentas de resultados traen lo del ejercicio; lo de años anteriores está en 304.";
        Titulos(h, 6, ["Cuenta", "Nombre", "Saldo inicial deudor", "Saldo inicial acreedor", "Cargos", "Abonos", "Saldo final deudor", "Saldo final acreedor", "Va en el estado"]);
        var fila = 7;
        var filas = new List<FilaDeBalanza>();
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
            var vaEn = VaEn(c.Cuenta);
            h.Cell(fila, 9).Value = vaEn;
            filas.Add(new FilaDeBalanza(c.Cuenta, fila, vaEn));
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
        Anchos(h, [12, 40, 16, 16, 15, 15, 16, 16, 48]);
        h.SheetView.FreezeRows(6);
        return ($"Balanza!C{cuadre}", filas);
    }

    // ------------------------------------------------------------------------------------------------ índice

    private static void Indice(IXLWorksheet h, Datos d, string cuadreDePolizas, string cuadreDeBalanza, string cuadreDeEstados, bool hayNotas,
        string? cuadreDeBancos, string? cuadreDeDiot, IReadOnlyList<string> deImpuestos)
    {
        var avisosDelIndice = new List<string>();
        Encabezado(h, "Respaldo del mes", d, 3);
        h.Cell(4, 1).Value = "Todo está ligado con fórmulas: si corriges una cifra de una póliza, se recalculan su auxiliar y la balanza.";
        Titulos(h, 6, ["Hoja", "Qué tiene", "Comprobación"]);
        (string Hoja, string Que, string? Formula)[] hojas =
        [
            ("Pólizas", $"{d.Polizas.Count} póliza(s) del mes, cada una con sus sumas iguales", cuadreDePolizas),
            ("Auxiliares", "Cada cuenta: saldo inicial, movimientos y saldo final", null),
            ("Balanza", "Balanza de comprobación del mes", cuadreDeBalanza),
            ("Estados financieros", "Situación financiera y resultado integral, calculados desde la balanza", cuadreDeEstados),
        ];
        var lista = hojas.ToList();
        if (hayNotas)
        {
            lista.Add(("Notas", "Notas a los estados financieros (texto y sus tablas)", null));
        }

        if (cuadreDeBancos is not null)
        {
            lista.Add(("Conciliación bancaria", "Cada estado de cuenta: su cuadre, sus movimientos y contra los bancos de la balanza", cuadreDeBancos));
        }

        if (cuadreDeDiot is not null)
        {
            lista.Add(("DIOT", "Un renglón por proveedor con sus totales (fórmulas) contra los del cálculo, y lo que no entra", cuadreDeDiot));
        }

        if (deImpuestos.Contains(PapelIlegible))
        {
            avisosDelIndice.Add("El papel de trabajo de impuestos llegó dañado y no se incluyó: descárgalo desde «Impuestos al día».");
        }

        foreach (var hoja in deImpuestos.Where(x => x != PapelIlegible))
        {
            lista.Add((hoja, "Papel de trabajo del ISR y el IVA (del cálculo de impuestos, con sus fórmulas y fundamento)", null));
        }

        hojas = [.. lista];
        var fila = 7;
        var avisos = d.Avisos.Concat(avisosDelIndice).ToList();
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

        if (avisos.Count > 0)
        {
            fila++;
            h.Cell(fila++, 1).Value = "Avisos";
            h.Cell(fila - 1, 1).Style.Font.Bold = true;
            foreach (var a in avisos)
            {
                h.Cell(fila++, 1).Value = "• " + a;
            }
        }

        Anchos(h, [16, 60, 16]);
    }

    // ------------------------------------------------------------------------------------------------ estados financieros

    /// <summary>
    /// El renglón de los estados financieros donde va una cuenta: en el balance, «sección · rubro» del código agrupador
    /// (Activo a corto plazo · Efectivo y equivalentes de efectivo); en resultados, el renglón del estado de resultado
    /// integral (Costo de ventas…).
    /// </summary>
    public static string VaEn(string cuenta)
    {
        var rubro = HojaContable.Rubro(cuenta);
        if (EstadoDeResultados.EsDeResultados(cuenta))
        {
            return "Resultados · " + EstadoDeResultados.DelRenglon(EstadoDeResultados.RenglonDe(rubro)).Nombre;
        }

        var cat = HojaContable.DelCatalogo(rubro) ?? HojaContable.DelCatalogo(cuenta);
        if (cat is null)
        {
            return cuenta.Length > 0 && cuenta[0] == '1' ? "Activo a corto plazo · Otros activos"
                : cuenta.Length > 0 && cuenta[0] == '2' ? "Pasivo a corto plazo · Otros pasivos" : "Capital contable · Otras cuentas de capital";
        }

        return $"{cat.Seccion} · {(cat.Rubro.Length > 0 ? cat.Rubro : cat.Nombre)}";
    }

    private static readonly string[] SeccionesDeActivo = ["Activo a corto plazo", "Activo a largo plazo"];
    private static readonly string[] SeccionesDePasivo = ["Pasivo a corto plazo", "Pasivo a largo plazo"];

    /// <returns>La celda que dice si Activo = Pasivo + Capital.</returns>
    private static string HojaDeEstados(IXLWorksheet h, Datos d, List<FilaDeBalanza> balanza)
    {
        Encabezado(h, "Estados financieros", d, 4);
        h.Cell(4, 1).Value = "Calculados con fórmulas desde la balanza (columna «Va en el estado»). Cifras en pesos mexicanos.";
        var fila = 6;

        // Estado de resultado integral (primero: el capital toma su utilidad)
        h.Cell(fila, 1).Value = "Estado de resultado integral";
        h.Cell(fila, 1).Style.Font.Bold = true;
        h.Cell(fila, 1).Style.Font.FontSize = 12;
        fila++;
        Titulos(h, fila, ["Concepto", $"{Meses[d.Mes - 1][..1].ToUpperInvariant()}{Meses[d.Mes - 1][1..]}", "Acumulado del ejercicio", ""]);
        fila++;
        var celda = new Dictionary<string, int>();
        foreach (var r in EstadoDeResultados.Renglones)
        {
            var etiqueta = "Resultados · " + r.Nombre;
            h.Cell(fila, 1).Value = r.Nombre;
            var signo = r.Acreedor ? "" : "-";
            // efecto en la utilidad: abonos − cargos del mes; acumulado: saldo final acreedor − deudor
            h.Cell(fila, 2).FormulaA1 = $"{signo}(SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$F:$F)-SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$E:$E))";
            h.Cell(fila, 3).FormulaA1 = $"{signo}(SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$H:$H)-SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$G:$G))";
            celda[r.Clave] = fila;
            fila++;
            if (r.Clave == "costo")
            {
                fila = Utilidad(h, fila, "Utilidad bruta", c => $"{c}{celda["ingresos"]}-{c}{celda["costo"]}", celda, "bruta");
            }
            else if (r.Clave == "otros")
            {
                fila = Utilidad(h, fila, "Utilidad de operación", c => $"{c}{celda["bruta"]}-{c}{celda["gastos"]}+{c}{celda["otros"]}", celda, "operacion");
            }
            else if (r.Clave == "participacion")
            {
                fila = Utilidad(h, fila, "Utilidad antes de impuestos a la utilidad",
                    c => $"{c}{celda["operacion"]}+{c}{celda["rif"]}+{c}{celda["participacion"]}", celda, "antes");
            }
        }

        fila = Utilidad(h, fila, "Utilidad (pérdida) neta", c => $"{c}{celda["antes"]}-{c}{celda["impuestos"]}", celda, "neta");
        h.Range(fila - 1, 1, fila - 1, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3FA");
        var neta = $"C{celda["neta"]}";
        fila += 2;

        // Estado de situación financiera
        h.Cell(fila, 1).Value = $"Estado de situación financiera al cierre de {Periodo(d.Anio, d.Mes)}";
        h.Cell(fila, 1).Style.Font.Bold = true;
        h.Cell(fila, 1).Style.Font.FontSize = 12;
        fila++;
        Titulos(h, fila, ["Concepto", "Importe", "", ""]);
        fila++;
        string Linea(string etiqueta, bool deudora) => deudora
            ? $"SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$G:$G)-SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$H:$H)"
            : $"SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$H:$H)-SUMIF(Balanza!$I:$I,\"{Criterio(etiqueta)}\",Balanza!$G:$G)";

        (int Fila, int Total) Seccion(string titulo, IEnumerable<string> secciones, bool deudora, string? extra = null, string? extraFormula = null)
        {
            h.Cell(fila, 1).Value = titulo;
            h.Cell(fila, 1).Style.Font.Bold = true;
            fila++;
            var subtotales = new List<int>();
            foreach (var sec in secciones)
            {
                var etiquetas = balanza.Select(b => b.VaEn).Where(v => v.StartsWith(sec + " · ", StringComparison.Ordinal)).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToList();
                if (etiquetas.Count == 0)
                {
                    continue;
                }

                h.Cell(fila, 1).Value = "  " + sec;
                h.Cell(fila, 1).Style.Font.Italic = true;
                fila++;
                var primera = fila;
                foreach (var e in etiquetas)
                {
                    h.Cell(fila, 1).Value = "    " + e[(sec.Length + 3)..];
                    h.Cell(fila, 2).FormulaA1 = Linea(e, deudora);
                    fila++;
                }

                h.Cell(fila, 1).Value = "  Total " + sec.ToLowerInvariant();
                h.Cell(fila, 2).FormulaA1 = $"SUM(B{primera}:B{fila - 1})";
                h.Cell(fila, 2).Style.Border.TopBorder = XLBorderStyleValues.Thin;
                subtotales.Add(fila);
                fila++;
            }

            if (extra is not null)
            {
                h.Cell(fila, 1).Value = "  " + extra;
                h.Cell(fila, 2).FormulaA1 = extraFormula!;
                subtotales.Add(fila);
                fila++;
            }

            h.Cell(fila, 1).Value = "Total " + titulo.ToLowerInvariant();
            h.Cell(fila, 2).FormulaA1 = subtotales.Count == 0 ? "0" : "SUM(" + string.Join(",", subtotales.Select(f => $"B{f}")) + ")";
            h.Range(fila, 1, fila, 2).Style.Font.Bold = true;
            var total = fila;
            fila += 2;
            return (fila, total);
        }

        var activo = Seccion("Activo", SeccionesDeActivo, true).Total;
        var pasivo = Seccion("Pasivo", SeccionesDePasivo, false).Total;
        var capitales = balanza.Select(b => b.VaEn.Split(" · ")[0]).Where(s => !s.StartsWith("Activo", StringComparison.Ordinal)
            && !s.StartsWith("Pasivo", StringComparison.Ordinal) && s != "Resultados").Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList();
        if (capitales.Count == 0)
        {
            capitales.Add("Capital contable");
        }

        var capital = Seccion("Capital", capitales, false, "Resultado del ejercicio (del estado de resultado integral)", neta).Total;
        h.Cell(fila, 1).Value = "Total pasivo y capital";
        h.Cell(fila, 2).FormulaA1 = $"B{pasivo}+B{capital}";
        h.Range(fila, 1, fila, 2).Style.Font.Bold = true;
        fila++;
        h.Cell(fila, 1).Value = "¿Activo = Pasivo + Capital?";
        h.Cell(fila, 2).FormulaA1 = $"IF(ROUND(B{activo}-B{fila - 1},2)=0,\"Cuadra\",\"NO CUADRA\")";
        h.Range(fila, 1, fila, 2).Style.Font.Bold = true;
        h.Range(7, 2, fila - 1, 3).Style.NumberFormat.Format = Moneda;
        Anchos(h, [62, 18, 20, 4]);
        return $"'Estados financieros'!B{fila}";
    }

    /// <summary>El texto como criterio de SUMIF: sin comodines ni comillas sueltas.</summary>
    private static string Criterio(string e) => e.Replace("~", "~~").Replace("*", "~*").Replace("?", "~?").Replace("\"", "\"\"");

    private static int Utilidad(IXLWorksheet h, int fila, string nombre, Func<string, string> formula, Dictionary<string, int> celda, string clave)
    {
        h.Cell(fila, 1).Value = nombre;
        h.Cell(fila, 2).FormulaA1 = formula("B");
        h.Cell(fila, 3).FormulaA1 = formula("C");
        h.Range(fila, 1, fila, 3).Style.Font.Bold = true;
        h.Range(fila, 2, fila, 3).Style.Border.TopBorder = XLBorderStyleValues.Thin;
        celda[clave] = fila;
        return fila + 1;
    }

    // ------------------------------------------------------------------------------------------------ notas

    private static void HojaDeNotas(IXLWorksheet h, Datos d)
    {
        Encabezado(h, "Notas a los estados financieros", d, 3);
        h.Cell(4, 1).Value = "Las notas como salen en «Estados financieros › Notas». Sus tablas van con cifras (son la integración de los estados).";
        var fila = 6;
        foreach (var n in d.Notas!)
        {
            h.Cell(fila, 1).Value = $"{n.Numero}. {n.Titulo}" + (n.Normas.Length > 0 ? $" ({n.Normas})" : "");
            h.Cell(fila, 1).Style.Font.Bold = true;
            h.Cell(fila, 1).Style.Font.FontColor = XLColor.FromHtml("#1E3A5F");
            fila++;
            foreach (var p in n.Parrafos)
            {
                h.Cell(fila, 1).Value = p;
                h.Range(fila, 1, fila, 3).Merge().Style.Alignment.WrapText = true;
                h.Row(fila).Height = Math.Min(409, 15 * Math.Max(1, Math.Ceiling(p.Length / 110.0)));
                fila++;
            }

            if (n.Tabla.Count > 0)
            {
                Titulos(h, fila, ["Concepto", "Actual", "Anterior"]);
                fila++;
                foreach (var r in n.Tabla)
                {
                    h.Cell(fila, 1).Value = r.Concepto;
                    h.Cell(fila, 2).Value = r.Actual;
                    if (r.Anterior is { } a)
                    {
                        h.Cell(fila, 3).Value = a;
                    }

                    if (r.Total)
                    {
                        h.Range(fila, 1, fila, 3).Style.Font.Bold = true;
                    }

                    h.Range(fila, 2, fila, 3).Style.NumberFormat.Format = Moneda;
                    fila++;
                }
            }

            foreach (var f in n.PorCompletar.Where(f => string.IsNullOrWhiteSpace(f.Texto)))
            {
                h.Cell(fila, 1).Value = "Por completar: " + f.Pregunta;
                h.Cell(fila, 1).Style.Font.FontColor = XLColor.FromHtml("#B45309");
                fila++;
            }

            fila++;
        }

        Anchos(h, [70, 18, 18]);
    }

    // ------------------------------------------------------------------------------------------------ conciliación bancaria

    /// <returns>La celda que dice si los estados de cuenta cuadran.</returns>
    private static string HojaDeBancos(IXLWorksheet h, Datos d, List<FilaDeBalanza> balanza)
    {
        Encabezado(h, "Conciliación bancaria", d, 7);
        h.Cell(4, 1).Value = "Cada estado de cuenta: saldo inicial + abonos − cargos = saldo final (fórmulas), sus movimientos y cómo se concilió cada uno.";
        var fila = 6;
        var checks = new List<string>();
        var finales = new List<string>();
        foreach (var c in d.Conciliacion!.Cuentas)
        {
            var numero = c.Cuenta.Length > 4 ? "****" + c.Cuenta[^4..] : c.Cuenta;      // el número completo no va
            h.Cell(fila, 1).Value = $"{c.Banco} · {c.Tipo} {numero}".Trim();
            h.Range(fila, 1, fila, 7).Style.Font.Bold = true;
            h.Range(fila, 1, fila, 7).Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3FA");
            fila++;
            Titulos(h, fila, ["Fecha", "Concepto", "Contraparte", "Cargos (sale)", "Abonos (entra)", "Saldo del banco", "Conciliación"]);
            fila++;
            decimal? Declarado(params string[] palabras) => c.Cuadre.FirstOrDefault(r => palabras.Any(p => r.Concepto.Contains(p, StringComparison.OrdinalIgnoreCase)))?.Declarado;
            var filaInicial = fila;
            h.Cell(fila, 2).Value = "Saldo inicial (estado de cuenta)";
            h.Cell(fila, 6).Value = Declarado("inicial", "anterior") ?? 0;
            fila++;
            var primera = fila;
            foreach (var m in c.Movimientos)
            {
                h.Cell(fila, 1).Value = m.Fecha ?? "";
                h.Cell(fila, 2).Value = m.Concepto;
                h.Cell(fila, 3).Value = m.Contraparte;
                var cargo = m.Naturaleza == "cargo";
                h.Cell(fila, cargo ? 4 : 5).Value = m.Importe;
                h.Cell(fila, 6).FormulaA1 = $"F{fila - 1}-D{fila}+E{fila}";
                h.Cell(fila, 7).Value = m.Conciliacion is { } k ? $"{k.Estado}{(k.Motivo.Length > 0 ? " · " + k.Motivo : "")}" : "";
                fila++;
            }

            var ultima = fila - 1;
            h.Cell(fila, 2).Value = "Totales y saldo final calculado";
            h.Cell(fila, 4).FormulaA1 = ultima >= primera ? $"SUM(D{primera}:D{ultima})" : "0";
            h.Cell(fila, 5).FormulaA1 = ultima >= primera ? $"SUM(E{primera}:E{ultima})" : "0";
            h.Cell(fila, 6).FormulaA1 = $"F{filaInicial}-D{fila}+E{fila}";
            h.Range(fila, 2, fila, 6).Style.Font.Bold = true;
            var calculado = fila;
            fila++;
            h.Cell(fila, 2).Value = "Saldo final según el estado de cuenta";
            h.Cell(fila, 6).Value = Declarado("final", "actual") ?? 0;
            fila++;
            h.Cell(fila, 2).Value = "¿Cuadra?";
            h.Cell(fila, 6).FormulaA1 = $"IF(ROUND(F{calculado}-F{fila - 1},2)=0,\"Cuadra\",\"NO CUADRA\")";
            h.Cell(fila, 6).Style.Font.Bold = true;
            checks.Add($"F{fila}");
            finales.Add($"F{fila - 1}");
            h.Range(filaInicial, 4, fila - 1, 6).Style.NumberFormat.Format = Moneda;
            fila += 2;
        }

        // Contra los libros: los bancos (102) de la balanza
        var deBancos = balanza.Where(b => b.Cuenta.StartsWith("102", StringComparison.Ordinal)).ToList();
        h.Cell(fila, 2).Value = "Saldo final de los estados de cuenta";
        h.Cell(fila, 6).FormulaA1 = finales.Count == 0 ? "0" : string.Join("+", finales);
        fila++;
        h.Cell(fila, 2).Value = "Bancos en la balanza (102)";
        h.Cell(fila, 6).FormulaA1 = deBancos.Count == 0 ? "0" : string.Join("+", deBancos.Select(b => $"Balanza!G{b.Fila}-Balanza!H{b.Fila}"));
        fila++;
        h.Cell(fila, 2).Value = "Diferencia (partidas en conciliación: movimientos sin registrar, cheques en tránsito…)";
        h.Cell(fila, 6).FormulaA1 = $"F{fila - 2}-F{fila - 1}";
        h.Range(fila - 2, 6, fila, 6).Style.NumberFormat.Format = Moneda;
        h.Range(fila, 2, fila, 6).Style.Font.Bold = true;
        fila += 2;
        h.Cell(fila, 2).Value = "¿Todos los estados de cuenta cuadran?";
        h.Cell(fila, 6).FormulaA1 = checks.Count == 0 ? "\"\"" : $"IF(AND({string.Join(",", checks.Select(x => $"{x}=\"Cuadra\""))}),\"Cuadra\",\"NO CUADRA\")";
        h.Cell(fila, 6).Style.Font.Bold = true;
        Anchos(h, [11, 46, 26, 15, 15, 16, 40]);
        return $"'Conciliación bancaria'!F{fila}";
    }

    // ------------------------------------------------------------------------------------------------ impuestos y DIOT

    /// <summary>Marca de que el papel de impuestos vino dañado (no es una hoja).</summary>
    private const string PapelIlegible = "|papel ilegible|";

    /// <summary>Copia las hojas del papel de trabajo de impuestos (con sus nombres, para que sus fórmulas sigan ligadas).</summary>
    private static List<string> CopiarPapelDeImpuestos(XLWorkbook libro, byte[]? papel)
    {
        var copiadas = new List<string>();
        if (papel is not { Length: > 0 })
        {
            return copiadas;
        }

        XLWorkbook origen;
        try
        {
            origen = new XLWorkbook(new MemoryStream(papel));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return [PapelIlegible];      // el respaldo sale sin él; el índice lo dice
        }

        using var _ = origen;
        foreach (var hoja in origen.Worksheets)
        {
            if (libro.Worksheets.Contains(hoja.Name))
            {
                continue;      // no pisa una hoja del respaldo
            }

            hoja.CopyTo(libro, hoja.Name);
            copiadas.Add(hoja.Name);
        }

        return copiadas;
    }

    /// <returns>La celda que dice si los totales de la DIOT cuadran con los del cálculo.</returns>
    private static string HojaDeDiot(IXLWorksheet h, Datos d)
    {
        var diot = d.Diot!;
        Encabezado(h, "DIOT", d, 11);
        h.Cell(4, 1).Value = $"Declaración informativa de operaciones con terceros {diot.Periodo}. Por flujo de pagos (las PPD en el mes de su complemento). Vence: {diot.Vencimiento}.";
        Titulos(h, 6, ["RFC", "Nombre", "Tercero", "Operación", "CFDI", "Actos al 16 %", "IVA acreditable", "Tasa 0 %", "Exentos", "No objeto", "IVA retenido"]);
        var fila = 7;
        foreach (var r in diot.Renglones)
        {
            h.Cell(fila, 1).SetValue(r.Rfc);
            h.Cell(fila, 2).Value = r.Nombre;
            h.Cell(fila, 3).Value = r.TipoTercero;
            h.Cell(fila, 4).Value = r.TipoOperacionTexto.Length > 0 ? r.TipoOperacionTexto : r.TipoOperacion;
            h.Cell(fila, 5).Value = r.Cfdi;
            h.Cell(fila, 6).Value = r.Valor16;
            h.Cell(fila, 7).Value = r.IvaAcreditable;
            h.Cell(fila, 8).Value = r.Tasa0;
            h.Cell(fila, 9).Value = r.Exento;
            h.Cell(fila, 10).Value = r.NoObjeto;
            h.Cell(fila, 11).Value = r.RetIva;
            fila++;
        }

        var ultima = fila - 1;
        h.Cell(fila, 2).Value = "Totales (fórmulas)";
        foreach (var col in "EFGHIJK")
        {
            h.Cell(fila, col - 'A' + 1).FormulaA1 = $"SUM({col}7:{col}{ultima})";
        }

        h.Range(fila, 2, fila, 11).Style.Font.Bold = true;
        var totales = fila;
        fila++;
        var t = diot.Totales;
        h.Cell(fila, 2).Value = "Totales del cálculo";
        decimal[] delCalculo = [t.Valor16, t.IvaAcreditable, t.Tasa0, t.Exento, t.NoObjeto, t.RetIva];
        for (var i = 0; i < delCalculo.Length; i++)
        {
            h.Cell(fila, 6 + i).Value = delCalculo[i];
        }

        fila++;
        h.Cell(fila, 2).Value = "¿Cuadran?";
        h.Cell(fila, 6).FormulaA1 = string.Format(CultureInfo.InvariantCulture,
            "IF(AND({0}),\"Cuadra\",\"NO CUADRA\")", string.Join(",", "FGHIJK".Select(c => $"ROUND({c}{totales}-{c}{totales + 1},2)=0")));
        h.Cell(fila, 6).Style.Font.Bold = true;
        var cuadre = $"DIOT!F{fila}";
        h.Range(7, 6, fila - 1, 11).Style.NumberFormat.Format = Moneda;
        fila += 2;

        if (diot.Excluidos.Count > 0)
        {
            h.Cell(fila, 1).Value = "Lo que no entra en la DIOT y por qué";
            h.Cell(fila, 1).Style.Font.Bold = true;
            fila++;
            Titulos(h, fila, ["RFC", "Nombre", "Fecha", "Tipo", "", "Total", "Motivo"]);
            fila++;
            foreach (var x in diot.Excluidos)
            {
                h.Cell(fila, 1).SetValue(x.Rfc ?? "");
                h.Cell(fila, 2).Value = x.Nombre;
                h.Cell(fila, 3).Value = x.Fecha;
                h.Cell(fila, 4).Value = x.Tipo ?? "";
                h.Cell(fila, 6).Value = x.Total;
                h.Cell(fila, 6).Style.NumberFormat.Format = Moneda;
                h.Cell(fila, 7).Value = x.Motivo;
                fila++;
            }
        }

        foreach (var a in diot.Avisos)
        {
            h.Cell(++fila, 1).Value = "• " + a;
        }

        Anchos(h, [15, 34, 10, 22, 7, 15, 15, 14, 14, 14, 14]);
        h.SheetView.FreezeRows(6);
        return cuadre;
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
