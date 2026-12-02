using System.IO;
using System.Linq;
using AuxiliarContable.MotorFiscal;
using ClosedXML.Excel;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Exportaciones;

/// <summary>El respaldo del mes: pólizas → auxiliares → balanza, todo con fórmulas que se recalculan.</summary>
public class RespaldoDelMesTests
{
    private static PolizaContable Poliza(string tipo, int n, string fecha, string concepto, params (string Cuenta, decimal Debe, decimal Haber)[] movs) => new()
    {
        Tipo = tipo, Numero = n, Fecha = fecha, Concepto = concepto,
        Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Nombre = "N " + m.Cuenta, Debe = m.Debe, Haber = m.Haber, Texto = "t" }).ToList(),
    };

    private static RespaldoDelMes.Datos Datos() => new("Cliente de prueba", "CLU010101AB1", 2026, 11,
        [
            Poliza("Ingresos", 1, "2026-11-03", "Venta de contado", ("102.01", 1160, 0), ("401.01", 0, 1000), ("208.01", 0, 160)),
            Poliza("Egresos", 1, "2026-11-05", "Compra de mercancía", ("115.01", 500, 0), ("118.01", 80, 0), ("102.01", 0, 580)),
            Poliza("Diario", 1, "2026-11-20", "Mantenimiento a crédito", ("601.84", 100, 0), ("119.01", 16, 0), ("205.02", 0, 116)),
        ],
        [
            new("102.01", "Bancos nacionales", 2000, "D"),
            new("301.01", "Capital social", -2000, "A"),
            new("401.01", "Ventas", 0, "A"),
        ],
        ["Prueba"]);

    private static XLWorkbook Abrir(byte[] xlsx) => new(new MemoryStream(xlsx));

    [Fact]
    public void Las_hojas_cuadran_y_la_balanza_sale_de_los_auxiliares()
    {
        using var libro = Abrir(RespaldoDelMes.Armar(Datos()));
        libro.Worksheets.Select(h => h.Name).ShouldBe(["Índice", "Pólizas", "Auxiliares", "Balanza", "Estados financieros"]);
        libro.RecalculateAllFormulas();

        var pol = libro.Worksheet("Pólizas");
        pol.CellsUsed(c => c.GetString() == "NO CUADRA").ShouldBeEmpty();
        pol.CellsUsed(c => c.GetString() == "Cuadra").Count().ShouldBe(4);      // tres pólizas y el total

        var bal = libro.Worksheet("Balanza");
        var bancos = bal.RowsUsed().First(r => r.Cell(1).GetString() == "102.01");
        (bancos.Cell(3).GetDouble(), bancos.Cell(5).GetDouble(), bancos.Cell(6).GetDouble(), bancos.Cell(7).GetDouble()).ShouldBe((2000, 1160, 580, 2580));
        var capital = bal.RowsUsed().First(r => r.Cell(1).GetString() == "301.01");
        (capital.Cell(4).GetDouble(), capital.Cell(8).GetDouble()).ShouldBe((2000, 2000));
        var acreedores = bal.RowsUsed().First(r => r.Cell(1).GetString() == "205.02");
        acreedores.Cell(8).GetDouble().ShouldBe(116);
        bal.CellsUsed(c => c.GetString() == "Cuadra").ShouldHaveSingleItem();

        // El auxiliar de una cuenta acreedora lleva su saldo positivo
        var aux = libro.Worksheet("Auxiliares");
        var ventas = aux.RowsUsed().First(r => r.Cell(1).GetString().StartsWith("401.01"));
        var finalDeVentas = aux.Row(ventas.RowNumber() + 3);
        finalDeVentas.Cell(3).GetString().ShouldBe("Totales del mes y saldo final");
        finalDeVentas.Cell(6).GetDouble().ShouldBe(1000);

        libro.Worksheet("Índice").CellsUsed(c => c.GetString() == "Cuadra").Count().ShouldBe(3);

        // Estados: utilidad = 1000 − 100 de gastos (la mercancía está en inventario); Activo = Pasivo + Capital
        var ef = libro.Worksheet("Estados financieros");
        double Valor(string concepto, int col = 3) => ef.RowsUsed().First(r => r.Cell(1).GetString().Trim() == concepto).Cell(col).GetDouble();
        Valor("Ventas o ingresos, netos").ShouldBe(1000);
        Valor("Gastos generales").ShouldBe(100);
        Valor("Utilidad (pérdida) neta").ShouldBe(900);
        Valor("Utilidad (pérdida) neta", 2).ShouldBe(900);
        Valor("Total activo", 2).ShouldBe(2000 + 1160 - 580 + 500 + 80 + 16);
        Valor("Total pasivo", 2).ShouldBe(160 + 116);
        Valor("Total capital", 2).ShouldBe(2000 + 900);
        ef.CellsUsed(c => c.GetString() == "Cuadra").ShouldHaveSingleItem();
    }

    [Fact]
    public void Lleva_notas_y_conciliacion_bancaria_sin_el_numero_completo_de_la_cuenta()
    {
        var conciliacion = new ResultadoDeConciliacion
        {
            Cuentas =
            [
                new CuentaLeida
                {
                    Banco = "BANCO X", Tipo = "Cheques", Cuenta = "0123456789",
                    Cuadre = [new RenglonDeCuadre { Concepto = "Saldo inicial", Declarado = 2000 }, new RenglonDeCuadre { Concepto = "Saldo final", Declarado = 2580 }],
                    Movimientos =
                    [
                        new MovimientoLeido { Fecha = "2026-11-03", Concepto = "DEPOSITO", Naturaleza = "abono", Importe = 1160 },
                        new MovimientoLeido { Fecha = "2026-11-05", Concepto = "SPEI", Naturaleza = "cargo", Importe = 580,
                            Conciliacion = new ConciliacionDeMovimiento { Estado = "con_factura", Motivo = "UUID" } },
                    ],
                },
            ],
        };
        var notas = new[] { new MiNegocio.NotaDto { Numero = 1, Titulo = "Efectivo", Parrafos = ["Lo que hay en bancos."],
            Tabla = [new MiNegocio.RenglonDeNotaDto { Concepto = "Bancos", Actual = 2580 }] } };
        using var libro = Abrir(RespaldoDelMes.Armar(Datos() with { Conciliacion = conciliacion, Notas = notas }));
        libro.RecalculateAllFormulas();
        libro.Worksheets.Select(h => h.Name).ShouldContain("Notas");
        var b = libro.Worksheet("Conciliación bancaria");
        b.CellsUsed(c => c.GetString().Contains("0123456789")).ShouldBeEmpty();
        b.CellsUsed(c => c.GetString().Contains("****6789")).ShouldNotBeEmpty();
        b.CellsUsed(c => c.GetString() == "NO CUADRA").ShouldBeEmpty();
        b.CellsUsed(c => c.GetString() == "Cuadra").Count().ShouldBe(2);
        var diferencia = b.RowsUsed().First(r => r.Cell(2).GetString().StartsWith("Diferencia"));
        diferencia.Cell(6).GetDouble().ShouldBe(0);      // estado de cuenta 2580 = bancos en la balanza 2580
    }

    [Fact]
    public void Si_se_corrige_una_poliza_se_recalculan_el_auxiliar_y_la_balanza()
    {
        using var libro = Abrir(RespaldoDelMes.Armar(Datos()));
        var pol = libro.Worksheet("Pólizas");
        var cargoABancos = pol.RowsUsed().First(r => r.Cell(3).GetString() == "102.01" && r.Cell(6).GetDouble() == 1160);
        cargoABancos.Cell(6).Value = 1200;
        libro.RecalculateAllFormulas();

        var bal = libro.Worksheet("Balanza");
        var bancos = bal.RowsUsed().First(r => r.Cell(1).GetString() == "102.01");
        (bancos.Cell(5).GetDouble(), bancos.Cell(7).GetDouble()).ShouldBe((1200, 2620));
        pol.CellsUsed(c => c.GetString() == "NO CUADRA").Count().ShouldBe(2);        // la póliza y el total
        bal.CellsUsed(c => c.GetString() == "NO CUADRA").ShouldHaveSingleItem();
    }

    [Fact]
    public void Lleva_la_diot_formulada_y_el_papel_de_impuestos_del_motor_con_sus_fórmulas_ligadas()
    {
        byte[] papel;
        using (var p = new XLWorkbook())
        {
            var isr = p.Worksheets.Add("ISR");
            isr.Cell(1, 1).Value = 1000;
            var resumen = p.Worksheets.Add("Resumen");
            resumen.Cell(1, 1).FormulaA1 = "ISR!A1*0.3";
            using var ms = new MemoryStream();
            p.SaveAs(ms);
            papel = ms.ToArray();
        }

        var diot = new DiotDelMotor
        {
            Periodo = "noviembre de 2026", Vencimiento = "2026-12-31",
            Renglones =
            [
                new RenglonDeDiot { Rfc = "ALC010101AB1", Nombre = "LOS ALCATRACES", TipoTercero = "04", TipoOperacion = "85", Cfdi = 2, Valor16 = 1000, IvaAcreditable = 160 },
                new RenglonDeDiot { Rfc = "HLE010101AB1", Nombre = "HARINERA", TipoTercero = "04", TipoOperacion = "85", Cfdi = 1, Valor16 = 500, IvaAcreditable = 80, Tasa0 = 200 },
            ],
            Totales = new TotalesDeDiot { Valor16 = 1500, IvaAcreditable = 240, Tasa0 = 200 },
            Excluidos = [new CfdiFueraDeDiot { Rfc = "XAXX010101000", Nombre = "Público", Total = 50, Motivo = "Sin IVA trasladado" }],
        };
        using var libro = Abrir(RespaldoDelMes.Armar(Datos() with { PapelDeImpuestos = papel, Diot = diot }));
        libro.Worksheets.Select(h => h.Name).ShouldContain("DIOT");
        libro.Worksheets.Select(h => h.Name).ShouldContain("ISR");
        libro.RecalculateAllFormulas();
        libro.Worksheet("Resumen").Cell(1, 1).GetDouble().ShouldBe(300);
        libro.Worksheet("DIOT").CellsUsed(c => c.GetString() == "Cuadra").ShouldHaveSingleItem();
        libro.Worksheet("Índice").CellsUsed(c => c.GetString() == "ISR").ShouldNotBeEmpty();
    }

    [Fact]
    public void Si_el_papel_de_impuestos_llega_danado_sale_sin_el_y_lo_avisa()
    {
        using var libro = Abrir(RespaldoDelMes.Armar(Datos() with { PapelDeImpuestos = [1, 2, 3, 4] }));
        libro.Worksheets.Count.ShouldBe(5);
        libro.Worksheet("Índice").CellsUsed(c => c.GetString().Contains("llegó dañado")).ShouldNotBeEmpty();
    }

    [Fact]
    public void Sin_polizas_sale_igual_con_los_saldos_iniciales()
    {
        using var libro = Abrir(RespaldoDelMes.Armar(Datos() with { Polizas = [] }));
        libro.RecalculateAllFormulas();
        libro.Worksheet("Balanza").CellsUsed(c => c.GetString() == "Cuadra").ShouldHaveSingleItem();
        libro.Worksheet("Índice").CellsUsed(c => c.GetString().Contains("Prueba")).ShouldNotBeEmpty();
    }
}
