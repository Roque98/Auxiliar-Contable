using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;
using static AuxiliarContable.LibrosContables.LibrosContablesAppService;

namespace AuxiliarContable.LibrosContables;

public class PolizasEInventarioTests
{
    private static MovimientoManualDto M(string cuenta, decimal debe, decimal haber) => new() { Cuenta = cuenta, Debe = debe, Haber = haber };

    [Fact]
    public void La_poliza_a_mano_tiene_que_cuadrar()
    {
        Validar(Limpiar([M("601.84", 100, 0), M("102.01", 0, 100)])).ShouldBeNull();
        Validar(Limpiar([M("601.84", 100, 0), M("102.01", 0, 90)]))!.ShouldContain("No cuadra");
        Validar(Limpiar([M("601.84", 100, 0)]))!.ShouldContain("dos movimientos");
        Validar(Limpiar([M("601.84", 100, 100), M("102.01", 0, 0)]))!.ShouldContain("renglón 1");
        Validar(Limpiar([M("", 100, 0), M("102.01", 0, 100)]))!.ShouldContain("Falta la cuenta");
    }

    [Fact]
    public void Los_servicios_no_son_inventario()
    {
        EsBien("50202306", "H87").ShouldBeTrue();
        EsBien("80111600", "H87").ShouldBeFalse();
        EsBien("50202306", "E48").ShouldBeFalse();
    }

    private static RenglonParaInventario R(string fecha, bool venta, decimal cantidad, decimal importe, string tipo = "I") =>
        new(DateOnly.Parse(fecha), tipo, venta, "50202306", "H87", "Pieza", "Refresco 600 ml", cantidad, importe, 1, null, "X");

    [Fact]
    public void Kardex_a_costo_promedio()
    {
        var p = Kardex(new List<RenglonParaInventario>
        {
            R("2026-12-10", false, 10, 100),   // inicial: 10 a $10
            R("2027-01-05", false, 10, 200),   // entra 10 a $20 -> 20 a $15
            R("2027-01-20", true, 5, 150),     // sale 5 a $15 = 75
            R("2027-02-01", true, 1, 30, "E"), // devuelve 1 el cliente
        }, 2027, porClave: false).Single();

        p.ExistenciaInicial.ShouldBe(10);
        p.ValorInicial.ShouldBe(100);
        p.Entradas.ShouldBe(10);
        p.Salidas.ShouldBe(4);
        p.ExistenciaFinal.ShouldBe(16);
        p.ValorFinal.ShouldBe(240);
        p.CostoDeVentas.ShouldBe(60);
        p.ImporteVendido.ShouldBe(120);
        p.Clase.ShouldBe("Mercancía");
        p.Negativo.ShouldBeFalse();
        p.Kardex.Count.ShouldBe(3);
    }

    [Fact]
    public void Marca_cuando_sale_mas_de_lo_que_entra()
    {
        var p = Kardex([R("2027-03-01", true, 2, 50)], 2027, porClave: true).Single();
        p.Negativo.ShouldBeTrue();
        p.Clase.ShouldBe("Solo ventas");
    }
}
