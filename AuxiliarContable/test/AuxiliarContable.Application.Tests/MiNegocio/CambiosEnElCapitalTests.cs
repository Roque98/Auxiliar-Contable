using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;
using C = AuxiliarContable.MiNegocio.CambiosEnElCapital;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El estado de cambios en el capital (NIF B-4) concilia cada rubro del capital: cada póliza que toca cuentas 3 cae en su
/// renglón por su contrapartida, los ingresos y gastos son la utilidad, y los saldos finales son la suma algebraica.
/// </summary>
public class CambiosEnElCapitalTests
{
    private static AnalisisDeProveedores.PolizaDelLibro P(int clave, int numero, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(clave, new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = $"{clave / 100}-{clave % 100:00}-15", Concepto = "x",
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    [Fact]
    public void Cada_poliza_en_su_renglon_y_los_saldos_finales_cuadran()
    {
        var iniciales = new[] { ("301.01", 100000m), ("304.01", 40000m), ("102.01", -140000m), ("401.01", 5000m) }; // 401 de otro año: acumulado
        var polizas = new[]
        {
            P(202602, 1, ("102.01", 30000, 0), ("301.02", 0, 30000)),                  // aportación de un socio
            P(202603, 2, ("304.01", 12000, 0), ("214.01", 0, 12000)),                  // decreto de dividendos
            P(202603, 3, ("304.01", 2000, 0), ("303.01", 0, 2000)),                    // reserva legal
            P(202604, 4, ("304.01", 10000, 0), ("301.01", 0, 10000)),                  // dividendo en acciones
            P(202605, 5, ("301.02", 5000, 0), ("102.01", 0, 5000)),                    // reembolso
            P(202605, 6, ("304.01", 1500, 0), ("115.01", 0, 1500)),                    // corrección de un error de años anteriores
            P(202606, 7, ("102.01", 50000, 0), ("401.01", 0, 50000)),                  // venta
            P(202606, 8, ("601.01", 20000, 0), ("102.01", 0, 20000)),                  // gasto
            P(202512, 9, ("102.01", 999, 0), ("301.01", 0, 999)),                      // antes del periodo: no entra
            P(202607, 10, ("102.01", 777, 0), ("301.01", 0, 777)),                     // después del corte: no entra
        };
        var r = C.Calcular(iniciales, 0, polizas, 202601, 202606);

        (r.Inicial[C.CapitalSocial], r.Inicial[C.Resultados]).ShouldBe((100000m, 45000m));
        r.Total(C.AportacionesDeCapital, C.CapitalSocial).ShouldBe(30000m);
        r.Total(C.Reembolsos, C.CapitalSocial).ShouldBe(-5000m);                       // sin netear con la aportación
        r.Total(C.Dividendos, C.Resultados).ShouldBe(-12000m);
        (r.Total(C.MovimientosDeReservas, C.Resultados), r.Total(C.MovimientosDeReservas, C.Reservas)).ShouldBe((-2000m, 2000m));
        (r.Total(C.Capitalizaciones, C.Resultados), r.Total(C.Capitalizaciones, C.CapitalSocial)).ShouldBe((-10000m, 10000m));
        r.Total(C.Ajustes, C.Resultados).ShouldBe(-1500m);
        r.Total(C.Utilidad).ShouldBe(30000m);

        (r.Final(C.CapitalSocial), r.Final(C.Reservas), r.Final(C.Resultados)).ShouldBe((135000m, 2000m, 49500m));
        r.CapitalAlInicio.ShouldBe(145000m);
        r.CapitalAlFinal.ShouldBe(186500m);                                             // 145,000 + 30,000 − 5,000 − 12,000 − 1,500 + 30,000
        r.HuboCierre.ShouldBeFalse();
    }

    [Fact]
    public void La_poliza_de_cierre_no_duplica_la_utilidad()
    {
        var polizas = new[]
        {
            P(202612, 1, ("102.01", 8000, 0), ("401.01", 0, 8000)),
            P(202612, 2, ("401.01", 8000, 0), ("305.01", 0, 8000)),                    // cierre del ejercicio
        };
        var r = C.Calcular([], 0, polizas, 202601, 202612);
        r.Total(C.Utilidad).ShouldBe(8000m);
        r.Final(C.Resultados).ShouldBe(8000m);
        r.HuboCierre.ShouldBeTrue();
    }

    [Fact]
    public void Apertura_a_mitad_del_anio_es_utilidad_del_ejercicio()
    {
        var r = C.Calcular([("301.01", 1000m)], 2500m, [], 202605, 202606);
        r.Total(C.Utilidad, C.Resultados).ShouldBe(2500m);
        r.CapitalAlFinal.ShouldBe(3500m);
    }

    [Fact]
    public void Columna_de_cada_cuenta()
    {
        C.ColumnaDe("301.01").ShouldBe(C.CapitalSocial);
        C.ColumnaDe("301").ShouldBe(C.CapitalSocial);
        C.ColumnaDe("301.03").ShouldBe(C.Aportaciones);
        C.ColumnaDe("301.04").ShouldBe(C.Prima);
        C.ColumnaDe("303.01").ShouldBe(C.Reservas);
        C.ColumnaDe("305.03").ShouldBe(C.Ori);
        C.ColumnaDe("306.01").ShouldBe(C.Resultados);
        C.ColumnaDe("302.02").ShouldBe(C.CapitalSocial);                                // patrimonio de una no lucrativa
        C.ColumnaDe("302.03").ShouldBe(C.Resultados);
        C.ColumnaDe("601.01").ShouldBe(C.Resultados);
    }
}
