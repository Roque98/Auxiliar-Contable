using System;
using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El inventario sale de las pólizas (115, 116, costo de ventas y ventas) y los productos, de los conceptos de los CFDI:
/// saldo, rotación, días de inventario, margen, y lo que lleva más de 90 días sin venderse.
/// </summary>
public class AnalisisDeInventariosTests
{
    private static AnalisisDeProveedores.PolizaDelLibro P(string fecha, int numero, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(int.Parse(fecha[..4]) * 100 + int.Parse(fecha[5..7]), new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = fecha, Concepto = "x", Rfc = "AAA010101AAA",
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    [Fact]
    public void Saldo_rotacion_dias_y_margen()
    {
        // Abre enero con 10,000 de mercancía; cada mes compra 6,000 y vende a 10,000 lo que le costó 6,000
        var polizas = new List<AnalisisDeProveedores.PolizaDelLibro>();
        for (var m = 1; m <= 6; m++)
        {
            var f = $"2026-{m:00}-10";
            polizas.Add(P(f, m * 10, ("115.01", 6000, 0), ("201.01", 0, 6000)));
            polizas.Add(P(f, m * 10 + 1, ("105.01", 11600, 0), ("401.01", 0, 10000), ("209.01", 0, 1600), ("501.01", 6000, 0), ("115.01", 0, 6000)));
        }

        polizas.Add(P("2026-06-30", 99, ("501.01", 500, 0), ("116.01", 0, 500)));     // estimación de obsoletos
        var apertura = new Dictionary<string, decimal> { ["115.01"] = 10000m };
        var c = AnalisisDeInventarios.Calcular(polizas, apertura, 202601, 2026, 6);

        c.Saldo.ShouldBe(10000m);
        c.Estimacion.ShouldBe(500m);
        c.PorMes.Count.ShouldBe(6);                         // de enero (primer mes con información) a junio
        c.PorMes[0].ShouldBe(new AnalisisDeInventarios.Mes(202601, 6000m, 6000m, 10000m, 6000m, 10000m));
        c.CostoDeVentasDelAnio.ShouldBe(36500m);
        c.VentasDelAnio.ShouldBe(60000m);
        c.MargenBruto.ShouldBe(39.2m);                      // (60,000 − 36,500) / 60,000
        c.InventarioPromedio.ShouldBe(10000m);
        // Costo de seis meses llevado a un año: 36,500 / 6 × 12 = 73,000; entre 10,000 de promedio = 7.3 vueltas, 50 días
        c.Rotacion.ShouldBe(7.3m);
        c.DiasDeInventario.ShouldBe(50);
    }

    [Fact]
    public void Productos_que_compra_y_vende_con_margen_y_lento_movimiento()
    {
        var org = Guid.NewGuid();
        AnalisisDePrecios.Linea L(string clave, string fecha, decimal cantidad, decimal precio) =>
            new(org, "X", "X", DateOnly.Parse(fecha), clave, "H87", "Pieza", "Producto " + clave, cantidad, precio);

        var compras = new[]
        {
            L("31161500", "2026-01-15", 100, 10), L("31161500", "2026-03-15", 100, 12),   // tornillos: 200 a 11 promedio
            L("40141700", "2026-01-20", 50, 100),                                          // válvulas: 50, vendió 10 en enero
            L("44121600", "2026-02-01", 30, 20),                                           // papelería: solo se compra
        };
        var ventas = new[] { L("31161500", "2026-06-20", 150, 20), L("40141700", "2026-01-30", 10, 150) };
        var p = AnalisisDeInventarios.Productos(compras, ventas, new DateOnly(2026, 6, 30));

        p.Select(x => x.Clave).ShouldBe(["40141700", "31161500"]);       // la papelería no entra; primero lo de lento movimiento
        var valvulas = p[0];
        (valvulas.Existencia, valvulas.DiasSinVender, valvulas.LentoMovimiento, valvulas.ValorDeExistencia).ShouldBe((40m, 151, true, 4000m));
        valvulas.Margen.ShouldBe(33.3m);
        var tornillos = p[1];
        (tornillos.CostoPromedio, tornillos.PrecioPromedio, tornillos.Margen, tornillos.Existencia, tornillos.LentoMovimiento).ShouldBe((11m, 20m, 45m, 50m, false));
    }

    [Fact]
    public void Dias_ponderados_por_importe()
    {
        AnalisisDeInventarios.Ponderado([(30, 100m), (60, 200m)]).ShouldBe(50);
        AnalisisDeInventarios.Ponderado([]).ShouldBeNull();
    }
}
