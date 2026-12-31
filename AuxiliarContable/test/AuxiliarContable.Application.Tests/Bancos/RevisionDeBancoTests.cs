using System.Collections.Generic;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace AuxiliarContable.Bancos;

public class RevisionDeBancoTests
{
    [Fact]
    public void Con_periodo_es_estado_de_cuenta_sin_periodo_es_reporte_y_el_comprobante_es_transferencia()
    {
        var conPeriodo = new CuentaLeida { PeriodoInicial = "2026-11-01", PeriodoFinal = "2026-11-30" };
        DeteccionDeBanco.Clase(TipoDeDocumento.EstadoDeCuenta, conPeriodo).ShouldBe("estado_de_cuenta");
        DeteccionDeBanco.Clase(TipoDeDocumento.EstadoDeCuenta, new CuentaLeida()).ShouldBe("reporte_de_movimientos");
        DeteccionDeBanco.Clase(TipoDeDocumento.ComprobanteDePago, null).ShouldBe("transferencia");
    }

    [Fact]
    public void Lee_tipo_de_cuenta_terminacion_y_saldos()
    {
        var c = new CuentaLeida
        {
            Tipo = "Tarjeta de Crédito", Cuenta = "0123-4567-8901",
            Cuadre = [new RenglonDeCuadre { Concepto = "Saldo anterior", Declarado = 100m }, new RenglonDeCuadre { Concepto = "Saldo al corte", Calculado = 80m }],
        };
        DeteccionDeBanco.TipoDeCuenta(c).ShouldBe("credito");
        DeteccionDeBanco.Terminacion(c).ShouldBe("8901");
        DeteccionDeBanco.Saldo(c, inicial: true).ShouldBe(100m);
        DeteccionDeBanco.Saldo(c, inicial: false).ShouldBe(80m);
        DeteccionDeBanco.TipoDeCuenta(new CuentaLeida { Tipo = "Cuenta de cheques" }).ShouldBe("debito");
    }

    [Fact]
    public void Lo_corregido_se_valida_y_guarda_lo_que_decia_antes()
    {
        var limpios = RevisionDeBancosAppService.Limpiar(new List<MovimientoRevisadoDto>
        {
            new() { Fecha = "2026-11-03", Concepto = " SPEI ", Naturaleza = "Abono", Importe = 10.005m, Editado = true, Antes = "importe 1.00" },
            new() { Fecha = "2026-11-04", Concepto = "Comisión", Naturaleza = "cargo", Importe = 5m, Antes = "no se guarda" },
        });
        limpios[0].Naturaleza.ShouldBe("abono");
        limpios[0].Concepto.ShouldBe("SPEI");
        limpios[0].Antes.ShouldBe("importe 1.00");
        limpios[1].Antes.ShouldBeNull();
        Should.Throw<UserFriendlyException>(() => RevisionDeBancosAppService.Limpiar([new() { Naturaleza = "otro", Importe = 1 }]));
        Should.Throw<UserFriendlyException>(() => RevisionDeBancosAppService.Limpiar([new() { Naturaleza = "cargo", Importe = -1 }]));
    }

    [Fact]
    public void La_terminacion_son_cuatro_digitos()
    {
        var r = new RevisionDeBanco(System.Guid.NewGuid(), System.Guid.NewGuid(), System.Guid.NewGuid());
        Should.Throw<UserFriendlyException>(() => r.Describir("estado_de_cuenta", "debito", "BBVA", "12345", null, null, null, null, null, null, null));
        r.Describir("estado_de_cuenta", "credito", " BBVA ", "4321", null, null, 1m, 2m, 3m, 4m, "columnas");
        r.Banco.ShouldBe("BBVA");
        r.Terminacion.ShouldBe("4321");
    }
}
