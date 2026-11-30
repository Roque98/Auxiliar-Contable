using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El dinero del negocio sale de las pólizas de caja y bancos: entradas y salidas por mes, a dónde se va y de dónde viene
/// (un traspaso entre cuentas propias no cuenta), cuántos días alcanza, y comisiones bancarias.
/// </summary>
public class AnalisisDeBancosTests
{
    private static AnalisisDeProveedores.PolizaDelLibro P(string fecha, int numero, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(int.Parse(fecha[..4]) * 100 + int.Parse(fecha[5..7]), new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = fecha, Concepto = "x", Rfc = "AAA010101AAA",
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static string Nombre(string cuenta) => cuenta switch
    {
        "601.01" => "Sueldos y salarios",
        "701.10" => "Comisiones bancarias",
        _ => "",
    };

    private static readonly AnalisisDeProveedores.PolizaDelLibro[] Libro =
    [
        P("2026-01-10", 1, ("102.01", 20000, 0), ("105.01", 0, 20000)),                      // cobro a un cliente
        P("2026-01-15", 2, ("201.01", 8000, 0), ("102.01", 0, 8000)),                        // pago a un proveedor
        P("2026-01-31", 3, ("601.01", 6000, 0), ("102.01", 0, 6000)),                        // nómina
        P("2026-02-05", 4, ("102.02", 5000, 0), ("102.01", 0, 5000)),                        // traspaso entre cuentas propias
        P("2026-02-17", 5, ("213.01", 1500, 0), ("102.01", 0, 1500)),                        // impuestos
        P("2026-02-28", 6, ("701.10", 100, 0), ("118.01", 16, 0), ("102.01", 0, 116)),       // comisión bancaria con IVA
        P("2026-03-03", 7, ("101.01", 3480, 0), ("401.01", 0, 3000), ("209.01", 0, 480)),    // venta de contado en caja
    ];

    [Fact]
    public void Entradas_salidas_destinos_y_dias_de_efectivo()
    {
        var b = AnalisisDeBancos.Calcular(Libro, 10000m, 2026, 3, Nombre);

        b.Saldo.ShouldBe(17864m);                                // 10,000 + 20,000 − 8,000 − 6,000 − 1,500 − 116 + 3,480
        b.Salidas["Proveedores"].ShouldBe(8000m);
        b.Salidas["Nómina"].ShouldBe(6000m);
        b.Salidas["Impuestos y cuotas (IMSS, SAT, estado)"].ShouldBe(1500m);
        b.Salidas["Intereses y comisiones bancarias"].ShouldBe(116m);
        b.Entradas["Cobros a clientes"].ShouldBe(20000m);
        b.Entradas["Ventas de contado"].ShouldBe(3480m);
        b.Salidas.ShouldNotContainKey("Traspasos entre tus cuentas");   // no es salida: el dinero sigue siendo suyo
        b.Comisiones.ShouldBe(100m);

        b.PorMes.Select(f => (f.Clave, f.Entradas, f.Salidas, f.Saldo)).ShouldBe([
            (202601, 20000m, 14000m, 16000m), (202602, 0m, 1616m, 14384m), (202603, 3480m, 0m, 17864m)]);
        // Salidas de los tres meses (14,000 + 1,616 + 0) / 90 días
        b.GastoDiario.ShouldBe(173.51m);
    }
}
