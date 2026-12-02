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
        libro.Worksheets.Select(h => h.Name).ShouldBe(["Índice", "Pólizas", "Auxiliares", "Balanza"]);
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

        libro.Worksheet("Índice").CellsUsed(c => c.GetString() == "Cuadra").Count().ShouldBe(2);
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
    public void Sin_polizas_sale_igual_con_los_saldos_iniciales()
    {
        using var libro = Abrir(RespaldoDelMes.Armar(Datos() with { Polizas = [] }));
        libro.RecalculateAllFormulas();
        libro.Worksheet("Balanza").CellsUsed(c => c.GetString() == "Cuadra").ShouldHaveSingleItem();
        libro.Worksheet("Índice").CellsUsed(c => c.GetString().Contains("Prueba")).ShouldNotBeEmpty();
    }
}
