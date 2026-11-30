using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El flujo de efectivo (NIF B-2) sale de las pólizas que mueven caja y bancos: cada contrapartida cae en operación,
/// inversión o financiamiento; el IVA sigue a la principal; la suma es el cambio en el efectivo y el método indirecto
/// llega a la misma operación.
/// </summary>
public class FlujosDeEfectivoTests
{
    private static AnalisisDeProveedores.PolizaDelLibro P(int numero, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(202603, new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = "2026-03-10", Concepto = "x",
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static string Nombre(string cuenta) => cuenta == "601.01" ? "Sueldos y salarios" : "";

    [Fact]
    public void Cada_contrapartida_en_su_actividad_y_cuadra_con_el_efectivo()
    {
        var polizas = new[]
        {
            P(1, ("102.01", 11600, 0), ("401.01", 0, 10000), ("208.01", 0, 1600)),            // venta de contado
            P(2, ("115.01", 5000, 0), ("118.01", 800, 0), ("201.01", 0, 5800)),               // compra a crédito: sin efectivo
            P(3, ("201.01", 5800, 0), ("102.01", 0, 5800)),                                    // pago al proveedor
            P(4, ("601.01", 8000, 0), ("216.01", 0, 500), ("102.01", 0, 7500)),               // nómina
            P(5, ("156.01", 20000, 0), ("118.01", 3200, 0), ("102.01", 0, 23200)),            // equipo de cómputo de contado
            P(6, ("613.01", 1000, 0), ("171.01", 0, 1000)),                                    // depreciación
            P(7, ("102.01", 50000, 0), ("204.01", 0, 50000)),                                  // préstamo bancario
            P(8, ("701.04", 500, 0), ("102.01", 0, 500)),                                      // intereses del préstamo
            P(9, ("102.01", 10000, 0), ("301.01", 0, 10000)),                                  // aportación de los socios
            P(10, ("155.01", 4000, 0), ("205.01", 0, 4000)),                                   // mobiliario a crédito
            P(11, ("114.01", 700, 0), ("102.01", 0, 700)),                                     // pago provisional de ISR
            P(12, ("102.02", 1000, 0), ("102.01", 0, 1000)),                                   // traspaso entre bancos
        };
        var r = FlujosDeEfectivo.Calcular(polizas, 202601, 202603, Nombre);

        r.Conceptos.Where(c => c.Actividad == FlujosDeEfectivo.Operacion).Select(c => (c.Nombre, c.Importe)).ShouldBe(
        [
            ("Cobros a clientes", 11600m), ("Pagos a proveedores de bienes y servicios", -5800m), ("Pagos a empleados", -7500m),
            ("Impuestos a la utilidad pagados o recuperados", -700m),
        ]);
        r.Conceptos.Where(c => c.Actividad == FlujosDeEfectivo.Inversion).Select(c => (c.Nombre, c.Importe))
            .ShouldBe([("Adquisición de propiedades, planta y equipo", -23200m)]);         // con su IVA
        r.Conceptos.Where(c => c.Actividad == FlujosDeEfectivo.Financiamiento).Select(c => (c.Nombre, c.Importe)).OrderBy(x => x.Nombre)
            .ShouldBe([("Aportaciones de capital", 10000m), ("Intereses pagados", -500m), ("Préstamos obtenidos", 50000m)]);

        (r.Total(FlujosDeEfectivo.Operacion), r.Total(FlujosDeEfectivo.Inversion), r.Total(FlujosDeEfectivo.Financiamiento)).ShouldBe((-2400m, -23200m, 59500m));
        r.CambioEnEfectivo.ShouldBe(33900m);                                                     // = −2,400 − 23,200 + 59,500

        // El indirecto llega a la misma operación
        r.Indirecto.Sum(x => x.Importe).ShouldBe(-2400m);
        r.Indirecto[0].ShouldBe(("Utilidad (pérdida) antes de impuestos a la utilidad", 500m));  // 10,000 − 8,000 − 1,000 − 500
        r.Indirecto.ShouldContain(x => x.Nombre.StartsWith("Partidas de inversión") && x.Importe == 1000m);
        r.Indirecto.ShouldContain(x => x.Nombre.StartsWith("Partidas de financiamiento") && x.Importe == 500m);
        r.Indirecto.ShouldContain(x => x.Nombre.StartsWith("Operaciones sin efectivo") && x.Importe == -4000m);
        r.Conceptos.Single(c => c.Nombre == "Cobros a clientes").Polizas.ShouldHaveSingleItem().Importe.ShouldBe(11600m);
    }

    [Fact]
    public void Clasificacion_de_cuentas()
    {
        FlujosDeEfectivo.Clasificar("501.01", "Materia prima directa").ShouldBe((FlujosDeEfectivo.Operacion, "proveedores"));
        FlujosDeEfectivo.Clasificar("602.07", "Prima vacacional").ShouldBe((FlujosDeEfectivo.Operacion, "empleados"));
        FlujosDeEfectivo.Clasificar("601.29", "Impuesto estatal sobre nóminas").ShouldBe((FlujosDeEfectivo.Operacion, "impuestos"));
        FlujosDeEfectivo.Clasificar("213.03", "ISR por pagar").ShouldBe((FlujosDeEfectivo.Operacion, "isr"));
        FlujosDeEfectivo.Clasificar("704.03", "Ganancia en venta de maquinaria").ShouldBe((FlujosDeEfectivo.Inversion, "activo_fijo"));
        FlujosDeEfectivo.Clasificar("701.10", "Comisiones bancarias").ShouldBe((FlujosDeEfectivo.Operacion, "otros"));
        FlujosDeEfectivo.Clasificar("214.01", "Dividendos por pagar").ShouldBe((FlujosDeEfectivo.Financiamiento, "capital"));
        FlujosDeEfectivo.Clasificar("252.01", "Préstamo bancario a largo plazo").ShouldBe((FlujosDeEfectivo.Financiamiento, "prestamos"));
        FlujosDeEfectivo.Acompanante("208.01").ShouldBeTrue();
        FlujosDeEfectivo.Acompanante("216.01").ShouldBeFalse();                                 // ISR de sueldos: pago a empleados
    }
}
