using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;
using A = AuxiliarContable.MiNegocio.EstadoDeActividades;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de actividades (NIF B-16): cada ingreso y gasto en el patrimonio de su cuenta, las liberaciones de restricciones
/// como reclasificaciones, las aportaciones de patrocinadores, y el patrimonio final igual al inicial más el cambio neto.
/// </summary>
public class EstadoDeActividadesTests
{
    private static AnalisisDeProveedores.PolizaDelLibro P(int clave, int numero, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(clave, new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = $"{clave / 100}-{clave % 100:00}-15", Concepto = "x",
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static string Nombre(string rubro) => rubro switch { "401" => "Ingresos", "603" => "Gastos de administración", "702" => "Productos financieros", _ => rubro };

    private static bool EsIngreso(string c) => c[0] == '4' || c.StartsWith("702");

    [Fact]
    public void Cada_movimiento_en_su_patrimonio_y_el_final_cuadra()
    {
        var restricciones = new A.Restricciones(["302.04", "401.31.02"], ["302.05"], []);
        var iniciales = new[] { ("302.01", 100000m), ("302.04", 20000m), ("102.01", -120000m) };
        var polizas = new[]
        {
            P(202602, 1, ("102.01", 30000, 0), ("401.31.01", 0, 30000)),                // donativo libre
            P(202603, 2, ("102.01", 15000, 0), ("401.31.02", 0, 15000)),                // donativo para un programa (temporal)
            P(202603, 3, ("102.01", 1000, 0), ("702.01", 0, 1000)),                     // intereses
            P(202604, 4, ("603.01", 12000, 0), ("102.01", 0, 12000)),                   // sueldos
            P(202605, 5, ("302.04", 8000, 0), ("302.01", 0, 8000)),                     // se cumplió el propósito: se libera
            P(202606, 6, ("102.01", 50000, 0), ("302.05", 0, 50000)),                   // fondo permanente
            P(202612, 7, ("401.31.01", 30000, 0), ("603.01", 0, 12000), ("302.03", 0, 18000)), // cierre: no entra
        };
        var r = A.Calcular(iniciales, [], polizas, 202601, 202612, restricciones, Nombre, EsIngreso);

        (r.Inicial[A.NoRestringido], r.Inicial[A.Temporal], r.Inicial[A.Permanente]).ShouldBe((100000m, 20000m, 0m));
        r.Movimientos.Where(m => m.Tipo == A.NoRestringido && m.Renglon == A.Donativos).Sum(m => m.Importe).ShouldBe(30000m);
        r.Movimientos.Where(m => m.Tipo == A.Temporal && m.Renglon == A.Donativos).Sum(m => m.Importe).ShouldBe(15000m);
        r.Movimientos.Where(m => m.Renglon == A.Reclasificaciones).Select(m => (m.Tipo, m.Importe)).ShouldBe([(A.NoRestringido, 8000m), (A.Temporal, -8000m)], ignoreOrder: true);
        r.Movimientos.Single(m => m.Renglon == A.Aportaciones).ShouldSatisfyAllConditions(m => m.Tipo.ShouldBe(A.Permanente), m => m.Importe.ShouldBe(50000m));
        r.Movimientos.Single(m => m.Clase == "gasto").ShouldSatisfyAllConditions(m => m.Renglon.ShouldBe("g603"), m => m.Importe.ShouldBe(-12000m));
        r.HuboCierre.ShouldBeTrue();
        r.PorFuncion.ShouldBeFalse();

        // 30,000 + 1,000 − 12,000 + 8,000 = 27,000; 15,000 − 8,000 = 7,000; 50,000
        (r.CambioNeto(A.NoRestringido), r.CambioNeto(A.Temporal), r.CambioNeto(A.Permanente)).ShouldBe((27000m, 7000m, 50000m));
        (r.Final(A.NoRestringido), r.Final(A.Temporal), r.Final(A.Permanente)).ShouldBe((127000m, 27000m, 50000m));
        r.AlFinal.ShouldBe(204000m);
    }

    [Fact]
    public void Gastos_por_funcion_si_se_dijo_cuales_son_de_programas()
    {
        var polizas = new[]
        {
            P(202602, 1, ("603.01", 5000, 0), ("102.01", 0, 5000)),
            P(202602, 2, ("603.40", 3000, 0), ("102.01", 0, 3000)),
        };
        var r = A.Calcular([], [], polizas, 202601, 202612, new A.Restricciones([], [], ["603.40"]), Nombre, EsIngreso);
        r.PorFuncion.ShouldBeTrue();
        r.Movimientos.Single(m => m.Renglon == A.Programas).Importe.ShouldBe(-3000m);
        r.Movimientos.Single(m => m.Renglon == A.Apoyo).Importe.ShouldBe(-5000m);
    }

    [Fact]
    public void Restricciones_validas_y_sin_contradiccion()
    {
        var d = MiNegocioAppService.LimpiarRestricciones(new RestriccionesDelPatrimonioDto { Temporales = [" 302.04 ", "302.04"], DeProgramas = ["603.40"] });
        (d.Temporales.Single(), d.DeProgramas.Single()).ShouldBe(("302.04", "603.40"));
        Should.Throw<Volo.Abp.UserFriendlyException>(() => MiNegocioAppService.LimpiarRestricciones(new RestriccionesDelPatrimonioDto { Temporales = ["302.04"], Permanentes = ["302.04"] }));
        Should.Throw<Volo.Abp.UserFriendlyException>(() => MiNegocioAppService.LimpiarRestricciones(new RestriccionesDelPatrimonioDto { DeProgramas = ["102.01"] }));
        Should.Throw<Volo.Abp.UserFriendlyException>(() => MiNegocioAppService.LimpiarRestricciones(new RestriccionesDelPatrimonioDto { Permanentes = ["fondo"] }));
    }
}
