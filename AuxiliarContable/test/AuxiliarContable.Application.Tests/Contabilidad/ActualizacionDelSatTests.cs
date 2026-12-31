using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Contabilidad;

public class ActualizacionDelSatTests
{
    private static readonly DateTime Hace = new(2026, 12, 30, 12, 0, 0, DateTimeKind.Utc);

    private static SolicitudDeDescargaMasiva Solicitud(bool emitidas, DateTime cuando, EstadoDeDescargaMasiva? fin = null, string? mensaje = null)
    {
        var s = new SolicitudDeDescargaMasiva(Guid.NewGuid(), Guid.NewGuid(), 2026, 12, emitidas, new DateTime(2026, 12, 1), cuando, true, cuando);
        if (fin is { } e)
        {
            s.Terminar(e, cuando.AddMinutes(30), mensaje);
        }

        return s;
    }

    [Fact]
    public void Sin_solicitudes_dice_nunca_y_por_que_no_es_automatica()
    {
        var d = ActualizacionDelSatAppService.Describir("El cliente no tiene su e.firma guardada en Credenciales.", [], TimeSpan.FromHours(8));
        d.Estado.ShouldBe("nunca");
        d.Automatica.ShouldBeFalse();
        d.PorQueNo!.ShouldContain("e.firma");
    }

    [Fact]
    public void Si_una_de_la_ultima_vuelta_fallo_avisa_y_dice_la_siguiente()
    {
        var d = ActualizacionDelSatAppService.Describir(null,
            [Solicitud(true, Hace, EstadoDeDescargaMasiva.Rechazada, "El SAT no respondió"), Solicitud(false, Hace.AddMinutes(-1), EstadoDeDescargaMasiva.Descargada)],
            TimeSpan.FromHours(8));
        d.Estado.ShouldBe("fallo");
        d.Detalle.ShouldBe("El SAT no respondió");
        d.ProximaUtc.ShouldBe(Hace.AddHours(8));
    }

    [Fact]
    public void En_proceso_y_al_dia()
    {
        ActualizacionDelSatAppService.Describir(null, [Solicitud(true, Hace)], TimeSpan.FromHours(8)).Estado.ShouldBe("en_proceso");
        ActualizacionDelSatAppService.Describir(null, [Solicitud(true, Hace, EstadoDeDescargaMasiva.Descargada), Solicitud(false, Hace, EstadoDeDescargaMasiva.SinFacturas)],
            TimeSpan.FromHours(8)).Estado.ShouldBe("al_dia");
    }
}
