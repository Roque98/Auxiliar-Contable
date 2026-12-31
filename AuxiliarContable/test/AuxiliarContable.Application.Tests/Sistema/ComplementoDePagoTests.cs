using System.Linq;
using System.Text;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Sistema;

/// <summary>El complemento de pago: cada pago y las facturas que paga con su parcialidad y saldos.</summary>
public class ComplementoDePagoTests
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:pago20="http://www.sat.gob.mx/Pagos20" Version="4.0" TipoDeComprobante="P">
          <cfdi:Complemento>
            <pago20:Pagos Version="2.0">
              <pago20:Pago FechaPago="2027-03-15T12:00:00" FormaDePagoP="03" MonedaP="MXN" Monto="1160.00">
                <pago20:DoctoRelacionado IdDocumento="aaaaaaaa-1111-2222-3333-444444444444" Serie="A" Folio="10" NumParcialidad="2" ImpSaldoAnt="2320.00" ImpPagado="1160.00" ImpSaldoInsoluto="1160.00" MonedaDR="MXN"/>
              </pago20:Pago>
            </pago20:Pagos>
          </cfdi:Complemento>
        </cfdi:Comprobante>
        """;

    [Fact]
    public void Lee_el_pago_y_la_factura_que_paga()
    {
        var pagos = ComplementoDePago.Leer(Encoding.UTF8.GetBytes(Xml.Trim()));
        var p = pagos.ShouldHaveSingleItem();
        p.Forma.ShouldBe("03");
        p.Monto.ShouldBe(1160m);
        var f = p.Documentos.ShouldHaveSingleItem();
        f.Uuid.ShouldBe("AAAAAAAA-1111-2222-3333-444444444444");
        f.SerieFolio.ShouldBe("A-10");
        f.Parcialidad.ShouldBe(2);
        f.SaldoAnterior.ShouldBe(2320m);
        f.SaldoInsoluto.ShouldBe(1160m);
    }

    [Fact]
    public void Una_factura_que_no_es_de_pago_no_trae_pagos()
    {
        ComplementoDePago.Leer(Encoding.UTF8.GetBytes(Xml.Trim().Replace("TipoDeComprobante=\"P\"", "TipoDeComprobante=\"I\""))).ShouldBeEmpty();
        ComplementoDePago.Leer(Encoding.UTF8.GetBytes("no es xml")).ShouldBeEmpty();
    }
}
