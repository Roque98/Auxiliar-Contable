using System;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace AuxiliarContable.Contabilidad;

/// <summary>El Descargador SAT y la descarga automática de «Mi información › Facturas»: qué rango se pide y cómo se dice.</summary>
public class DescargasDelClienteTests
{
    [Fact]
    public void Un_mes_entero()
    {
        var r = DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 2 });
        r.Desde.ShouldBe(new DateTime(2026, 2, 1));
        r.Hasta.ShouldBe(new DateTime(2026, 2, 28));
        r.Texto.ShouldBe("de febrero de 2026");
    }

    [Fact]
    public void Unos_dias_del_mes()
    {
        var r = DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 3, DiaDesde = 5, DiaHasta = 12 });
        r.Desde.ShouldBe(new DateTime(2026, 3, 5));
        r.Hasta.ShouldBe(new DateTime(2026, 3, 12));
        r.Texto.ShouldBe("del 5 al 12 de marzo de 2026");
        DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 3, DiaDesde = 7, DiaHasta = 7 }).Texto
            .ShouldBe("del 7 de marzo de 2026");
    }

    [Fact]
    public void Rechaza_dias_que_no_existen_o_sin_emitidas_ni_recibidas()
    {
        Should.Throw<UserFriendlyException>(() => DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 2, DiaDesde = 1, DiaHasta = 30 }));
        Should.Throw<UserFriendlyException>(() => DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 4, DiaDesde = 9, DiaHasta = 3 }));
        Should.Throw<UserFriendlyException>(() => DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 4, Emitidas = false, Recibidas = false }));
        Should.Throw<UserFriendlyException>(() => DescargasDelClienteAppService.Rango(new PedidoDeDescargaDto { Anio = 2026, Mes = 13 }));
    }

    [Fact]
    public void Le_habla_al_cliente_y_no_al_despacho()
    {
        DescargasDelClienteAppService.ParaElCliente("El cliente no tiene su e.firma guardada en Credenciales.")
            .ShouldContain("Datos y accesos › Contraseñas");
        DescargasDelClienteAppService.ParaElCliente("La e.firma del cliente ya venció: pídele la nueva.").ShouldStartWith("Tu e.firma ya venció");
        DescargasDelClienteAppService.QueBajar(new PedidoDeDescargaDto { Emitidas = true, Recibidas = false }).ShouldBe("facturas emitidas");
    }
}
