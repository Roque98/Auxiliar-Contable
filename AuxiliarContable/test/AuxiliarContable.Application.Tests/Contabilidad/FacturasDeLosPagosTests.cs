using System.Text;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Contabilidad;

public class FacturasDeLosPagosTests
{
    private const string Cabeza = """<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:pago20="http://www.sat.gob.mx/Pagos20" Version="4.0" Fecha="2026-11-10T10:00:00" """;

    [Fact]
    public void Un_complemento_dice_que_facturas_paga()
    {
        var xml = Cabeza + """Total="0" TipoDeComprobante="P"><cfdi:Emisor Rfc="AAA010101AAA"/><cfdi:Receptor Rfc="XAXX010101000"/><cfdi:Complemento><pago20:Pagos><pago20:Pago><pago20:DoctoRelacionado IdDocumento="9b8f6e2a-2222-4c3d-9e8f-000000000002" ImpPagado="100"/><pago20:DoctoRelacionado IdDocumento="9B8F6E2A-3333-4C3D-9E8F-000000000003"/></pago20:Pago><pago20:Pago><pago20:DoctoRelacionado IdDocumento="9B8F6E2A-2222-4C3D-9E8F-000000000002"/></pago20:Pago></pago20:Pagos></cfdi:Complemento></cfdi:Comprobante>""";

        FacturasDeLosPagos.QuePaga(Encoding.UTF8.GetBytes(xml))
            .ShouldBe(["9B8F6E2A-2222-4C3D-9E8F-000000000002", "9B8F6E2A-3333-4C3D-9E8F-000000000003"]);
    }

    [Fact]
    public void Una_factura_de_ingreso_no_paga_nada()
    {
        var xml = Cabeza + """Total="1160" TipoDeComprobante="I"><cfdi:Emisor Rfc="AAA010101AAA"/><cfdi:Receptor Rfc="XAXX010101000"/></cfdi:Comprobante>""";
        FacturasDeLosPagos.QuePaga(Encoding.UTF8.GetBytes(xml)).ShouldBeEmpty();
    }
}
