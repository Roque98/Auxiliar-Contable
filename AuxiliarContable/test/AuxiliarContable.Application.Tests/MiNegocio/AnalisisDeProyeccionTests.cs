using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>El dinero de las próximas 13 semanas al ritmo de los últimos tres meses, y la fórmula del crédito.</summary>
public class AnalisisDeProyeccionTests
{
    [Fact]
    public void Repite_el_ritmo_y_avisa_la_semana_en_rojo()
    {
        // Tres meses de 30 días (abril, junio, septiembre) = 90 días: entran 9,000 y salen 10,800 por mes
        var r = AnalisisDeProyeccion.Calcular(3000m,
        [
            new(2026, 4, 9000m, 10800m), new(2026, 6, 9000m, 10800m), new(2026, 9, 9000m, 10800m),
            new(2026, 1, 0m, 0m), // sin movimiento: no cuenta
        ], principal: 0.4m, desde: new DateOnly(2026, 10, 1))!;
        (r.EntradaSemanal, r.SalidaSemanal).ShouldBe((2100m, 2520m));
        r.Semanas.Count.ShouldBe(13);
        r.Semanas[0].Normal.ShouldBe(2580m);              // 3,000 − 420
        r.EnRojoNormal.ShouldBe(new DateOnly(2026, 11, 19)); // semana 8: 3,000 − 8 × 420 < 0
        // Presión: el principal (40 %) compra la mitad → entra 20 % menos
        r.EntradaSemanalPresion.ShouldBe(1680m);
        r.EnRojoPresion.ShouldBe(new DateOnly(2026, 10, 22)); // semana 4: 3,000 − 4 × 840 < 0
    }

    [Fact]
    public void Sin_movimiento_no_hay_proyeccion() =>
        AnalisisDeProyeccion.Calcular(1000m, [new(2026, 9, 0m, 0m)], 0, new DateOnly(2026, 10, 1)).ShouldBeNull();

    [Fact]
    public void Pago_y_monto_maximo_son_inversos()
    {
        var pago = AnalisisDeProyeccion.PagoMensual(100_000m, 24m, 12);
        pago.ShouldBe(9455.96m);
        AnalisisDeProyeccion.MontoMaximo(pago, 24m, 12).ShouldBe(100_000m, 1m);
        AnalisisDeProyeccion.PagoMensual(12_000m, 0m, 12).ShouldBe(1000m);
    }
}
