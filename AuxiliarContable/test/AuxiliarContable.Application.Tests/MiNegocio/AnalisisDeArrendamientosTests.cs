using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Las rentas salen de las pólizas con el RFC del arrendador: renta por mes, meses sin renta, aumento, retenciones hechas
/// contra las que tocan (persona moral que paga a persona física: 10 % de ISR, o 1.25 % en RESICO, y 2/3 del IVA).
/// </summary>
public class AnalisisDeArrendamientosTests
{
    private const string Arrendador = "PEPJ800101AB1";

    private static AnalisisDeProveedores.PolizaDelLibro P(string fecha, int numero, string rfc, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(int.Parse(fecha[..4]) * 100 + int.Parse(fecha[5..7]), new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = fecha, Concepto = "Juan Pérez · renta", Rfc = rfc,
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static string Nombre(string cuenta) => cuenta.StartsWith("603.45") ? "Arrendamiento a personas físicas residentes nacionales" : "";

    /// <summary>Renta de 10,000 + IVA 1,600; retiene 1,000 de ISR y 1,066.67 de IVA; paga el resto por banco.</summary>
    private static AnalisisDeProveedores.PolizaDelLibro Renta(int mes, decimal renta, decimal isr, decimal iva) =>
        P($"2026-{mes:00}-05", mes, Arrendador, ("603.45", renta, 0), ("118.01", renta * 0.16m, 0), ("216.03", 0, isr), ("216.10", 0, iva),
            ("102.01", 0, renta * 1.16m - isr - iva));

    [Fact]
    public void Renta_meses_sin_renta_aumento_y_retenciones()
    {
        var libro = new[]
        {
            P("2026-01-02", 100, Arrendador, ("184.02", 10000, 0), ("102.01", 0, 10000)),                 // depósito en garantía
            Renta(1, 10000, 1000, 1066.67m), Renta(2, 10000, 1000, 1066.67m),                              // marzo no tiene renta
            Renta(4, 10500, 0, 0),                                                                         // abril: subió y no retuvo
            P("2026-04-10", 200, "OTR010101AAA", ("601.84", 500, 0), ("102.01", 0, 500)),                  // otro proveedor: no es arrendador
        };
        var c = AnalisisDeArrendamientos.Calcular(libro, 2026, 4, Nombre, x => x.Split(" · ")[0]).ShouldHaveSingleItem().Value;

        c.Nombre.ShouldBe("Juan Pérez");
        c.RentaDelAnio.ShouldBe(30500m);
        c.Deposito.ShouldBe(10000m);
        (c.RetencionIsr, c.RetencionIva).ShouldBe((2000m, 2133.34m));
        AnalisisDeArrendamientos.Vigente(c).ShouldBe((202604, 10500m));
        AnalisisDeArrendamientos.Aumento(c, 2026, 4).ShouldBe(5m);
        AnalisisDeArrendamientos.MesesSinRenta(c, 2026, 4).ShouldBe(["2026-03"]);
        // 10 % de 30,500 y 2/3 de 4,880 de IVA
        AnalisisDeArrendamientos.Esperado(c, clienteEsMoral: true).ShouldBe((3050m, 3253.33m));
        AnalisisDeArrendamientos.Esperado(c, clienteEsMoral: false).ShouldBe((0m, 0m));
        c.Operaciones.Select(o => o.Tipo).ShouldBe(["deposito", "renta", "renta", "renta"]);
    }

    [Fact]
    public void Reconoce_la_retencion_de_resico()
    {
        var c = AnalisisDeArrendamientos.Calcular([Renta(1, 10000, 125, 1066.67m)], 2026, 1, Nombre, x => x).Values.Single();
        c.EsResico.ShouldBeTrue();
        AnalisisDeArrendamientos.Esperado(c, true).Isr.ShouldBe(125m);
    }
}
