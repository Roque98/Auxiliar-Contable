using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using AuxiliarContable.Exportaciones;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace AuxiliarContable.Exporting;

/// <summary>
/// El papel de trabajo de la nómina (pedido 29-nov-2026): el Excel da lo mismo que la calculadora del motor, mes por mes,
/// y como todo es fórmula, si el contador escribe las horas extra de marzo o cambia el salario, se recalcula solo.
/// </summary>
public class PapelDeTrabajoDeNominaTests
{
    private static readonly JsonElement Motor = JsonDocument.Parse(ProyeccionDeNominaDePrueba.Resultado).RootElement;

    private const string Inicio = """{"formato":"excel","contenido":"# Proyección de nómina 2027\n\nCon las prestaciones de ley.","calculo":{""";

    private static string Pedido(bool mesPorMes, string resumen = "") =>
        Inicio + resumen + "\"nomina\":{\"entrada\":" + ProyeccionDeNominaDePrueba.Entrada + ",\"mes_por_mes\":" + (mesPorMes ? "true" : "false") + "}}}";

    private static ArchivoGenerado Generar(string json)
    {
        var e = JsonDocument.Parse(json).RootElement;
        var calculo = CalculoDeArchivo.Leer(e)!.ConNomina(ProyeccionDeNominaDePrueba.Resultado);
        return ArchivoDesdeTexto.Generar(FormatoDeArchivo.Excel, null, e.GetProperty("contenido").GetString()!, calculo);
    }

    private static double Anual(string clave) => Motor.GetProperty("anual").GetProperty(clave).GetDouble();

    /// <summary>El renglón de la hoja cuyo concepto empieza así (la primera vez que aparece).</summary>
    private static int Renglon(IXLWorksheet hoja, string concepto) =>
        hoja.RowsUsed().First(r => r.Cell(1).GetString().StartsWith(concepto, StringComparison.Ordinal)).RowNumber();

    [Fact]
    public void Da_lo_mismo_que_el_motor_en_el_anio_y_mes_por_mes()
    {
        var archivo = Generar(Pedido(mesPorMes: false));

        var r = archivo.Resultados!.ToDictionary(x => x.Concepto, x => x.Valor!.Value);
        r["Sueldos y prestaciones (lo que se paga a los trabajadores)"].ShouldBe(Anual("total_percepciones"), 0.05);
        r["IMSS (cuotas del patrón)"].ShouldBe(Anual("imss_patron"), 0.5);
        r["Retiro (SAR)"].ShouldBe(Anual("retiro"), 0.5);
        r["Cesantía y vejez (patrón)"].ShouldBe(Anual("cesantia_vejez"), 0.5);
        r["INFONAVIT"].ShouldBe(Anual("infonavit"), 0.5);
        r["Impuesto sobre nóminas"].ShouldBe(Anual("isn"), 0.5);
        r["ISR que se retiene a los trabajadores (no es costo del patrón)"].ShouldBe(Anual("isr_retenido"), 0.5);
        r["Costo total para el patrón"].ShouldBe(Anual("costo_patron"), 1.0);
        r["Costo de la nómina como % de los ingresos"].ShouldBe(Anual("costo_patron") / 5_000_000, 0.0001);   // el resumen se redondea a 4 decimales

        using var libro = new XLWorkbook(new MemoryStream(archivo.Contenido));
        libro.RecalculateAllFormulas();
        var costo = libro.Worksheet(PapelDeTrabajoDeNomina.HojaDeCosto);
        var isr = libro.Worksheet("ISR retenido");
        var meses = Motor.GetProperty("meses").EnumerateArray().ToList();
        for (var m = 0; m < 12; m++)
        {
            var nombre = meses[m].GetProperty("nombre").GetString();
            costo.Cell(Renglon(costo, "Costo total para el patrón"), m + 2).GetDouble()
                .ShouldBe(meses[m].GetProperty("costo_patron").GetDouble(), 0.1, $"costo de {nombre}");
            isr.Cell(Renglon(isr, "ISR retenido del mes"), m + 2).GetDouble()
                .ShouldBe(meses[m].GetProperty("isr_retenido").GetDouble(), 0.02, $"ISR de {nombre}");
        }

        var datos = libro.Worksheet(PapelDeTrabajoDeNomina.HojaDeDatos);
        var grupos = Motor.GetProperty("grupos").EnumerateArray().ToList();
        datos.Cell(Renglon(datos, "Salario base de cotización"), 2).GetDouble().ShouldBe(grupos[0].GetProperty("sbc").GetDouble());
        datos.Cell(Renglon(datos, "Factor de integración"), 2).GetDouble().ShouldBe(grupos[0].GetProperty("factor_integracion").GetDouble());

        // Anual: los meses van plegados y a la vista el total.
        libro.Worksheet("Percepciones").Column(2).IsHidden.ShouldBeTrue();
        libro.Worksheet("Percepciones").Column(14).IsHidden.ShouldBeFalse();

        using var doc = SpreadsheetDocument.Open(new MemoryStream(archivo.Contenido), false);
        new OpenXmlValidator().Validate(doc).Select(e => e.Description).ShouldBeEmpty();
        var resumen = doc.WorkbookPart!.Workbook.Sheets!.Elements<DocumentFormat.OpenXml.Spreadsheet.Sheet>().First();
        ((WorksheetPart)doc.WorkbookPart.GetPartById(resumen.Id!)).DrawingsPart!.ChartParts.Single().ChartSpace.InnerXml.ShouldContain("pieChart");
    }

    [Fact]
    public void Si_el_contador_escribe_horas_extra_en_marzo_todo_se_recalcula()
    {
        using var libro = new XLWorkbook(new MemoryStream(Generar(Pedido(mesPorMes: true)).Contenido));
        libro.Worksheet("Percepciones").Column(2).IsHidden.ShouldBeFalse();
        var costo = libro.Worksheet(PapelDeTrabajoDeNomina.HojaDeCosto);
        var total = costo.Cell(Renglon(costo, "Costo total para el patrón"), 14);
        var marzo = costo.Cell(Renglon(costo, "Costo total para el patrón"), 4);
        libro.RecalculateAllFormulas();
        var antes = (Total: total.GetDouble(), Marzo: marzo.GetDouble());

        // 10 horas dobles en marzo a cada operativo (salario mínimo): 315.04 / 8 × 2 × 10 = 787.60 por trabajador.
        var percepciones = libro.Worksheet("Percepciones");
        percepciones.Cell(Renglon(percepciones, "Horas extra dobles del mes"), 4).Value = 10;
        libro.RecalculateAllFormulas();

        var importe = percepciones.RowsUsed().First(r => r.Cell(1).GetString() == "Horas extra").Cell(4).GetDouble();
        importe.ShouldBe(787.6, 0.001);
        marzo.GetDouble().ShouldBeGreaterThan(antes.Marzo + 5 * 787.6);   // más las cuotas e ISN que causan
        total.GetDouble().ShouldBe(antes.Total + (marzo.GetDouble() - antes.Marzo), 0.01);
        // Ganan el mínimo: las horas dobles dentro del límite están exentas y no se les retiene ISR por ellas.
        var exento = percepciones.RowsUsed().First(r => r.Cell(1).GetString() == "Exento: horas extra").Cell(4).GetDouble();
        exento.ShouldBe(787.6, 0.001);
    }

    [Fact]
    public void El_resumen_del_modelo_liga_sus_cuentas_a_la_nomina()
    {
        var resumen = """
            "resumen":[{"concepto":"Ingresos","ref":"ingresos"},{"concepto":"Nómina y sus contribuciones","ref":"nom_costo"},
                       {"concepto":"Utilidad antes de ISR","ref":"ingresos - nom_costo"}],
            "hojas":[{"nombre":"Datos","renglones":[{"id":"ingresos","concepto":"Ingresos","valor":5000000}]}],
            """;
        var r = Generar(Pedido(false, resumen)).Resultados!.ToDictionary(x => x.Concepto, x => x.Valor!.Value);
        r["Nómina y sus contribuciones"].ShouldBe(Anual("costo_patron"), 1.0);
        r["Utilidad antes de ISR"].ShouldBe(5_000_000 - Anual("costo_patron"), 1.0);

        Should.Throw<UserFriendlyException>(() => Generar(Pedido(false, resumen.Replace("\"id\":\"ingresos\"", "\"id\":\"nomina_x\"").Replace("ref\":\"ingresos\"", "ref\":\"nomina_x\""))))
            .Message.ShouldContain("«nom»");
    }

    /// <summary>
    /// 3-dic-2026: en el celular las hojas del ISN y del IMSS se veían vacías (el archivo guardaba la fórmula sin su valor).
    /// Cada fórmula lleva su valor ya calculado; y la hoja «Por trabajador» suma lo mismo que el costo total.
    /// </summary>
    [Fact]
    public void Las_formulas_llevan_su_valor_y_el_costo_por_trabajador_suma_el_total()
    {
        var archivo = Generar(Pedido(mesPorMes: true));
        using (var doc = SpreadsheetDocument.Open(new MemoryStream(archivo.Contenido), false))
        {
            var celdas = doc.WorkbookPart!.WorksheetParts
                .SelectMany(w => w.Worksheet.Descendants<DocumentFormat.OpenXml.Spreadsheet.Cell>())
                .Where(c => c.CellFormula is not null).ToList();
            celdas.Count.ShouldBeGreaterThan(100);
            celdas.Where(c => c.CellValue is null).ShouldBeEmpty();
        }

        using var libro = new XLWorkbook(new MemoryStream(archivo.Contenido));
        var hoja = libro.Worksheet(PapelDeTrabajoDeNomina.HojaPorTrabajador);
        // Por grupo: el costo de uno; si son varios, el renglón «Costo de los N» lo sustituye.
        var costos = 0d;
        var ultimo = 0d;
        foreach (var r in hoja.RowsUsed())
        {
            var concepto = r.Cell(1).GetString();
            if (concepto.StartsWith("Costo de este trabajador", StringComparison.Ordinal))
            {
                costos += ultimo = r.Cell(2).GetDouble();
            }
            else if (concepto.StartsWith("Costo de los ", StringComparison.Ordinal))
            {
                costos += r.Cell(2).GetDouble() - ultimo;
            }
        }

        var total = hoja.Cell(Renglon(hoja, "Costo total para el patrón"), 2).GetDouble();
        costos.ShouldBe(total, 1.0);
    }
}
