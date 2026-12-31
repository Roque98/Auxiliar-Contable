using System.Linq;
using System.Text;
using AuxiliarContable.Sistema;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Sistema;

public class HuellaFiscalTests
{
    private const string Factura = """
        <?xml version="1.0" encoding="UTF-8"?>
        <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0"
          Serie="A" Folio="15" Fecha="2026-12-03T10:00:00" FormaPago="03" MetodoPago="PUE" Moneda="MXN" SubTotal="1300.00" Total="1438.40" TipoDeComprobante="I">
          <cfdi:Emisor Rfc="AAA010101AAA" Nombre="PROVEEDOR SA" RegimenFiscal="601"/>
          <cfdi:Receptor Rfc="XAXX010101000" Nombre="CLIENTE" UsoCFDI="G03"/>
          <cfdi:Conceptos>
            <cfdi:Concepto ClaveProdServ="50202306" Cantidad="1" Descripcion="Refresco" ValorUnitario="1000.00" Importe="1000.00" ObjetoImp="02">
              <cfdi:Impuestos><cfdi:Traslados><cfdi:Traslado Base="1000.00" Impuesto="002" TipoFactor="Tasa" TasaOCuota="0.160000" Importe="160.00"/></cfdi:Traslados>
                <cfdi:Retenciones><cfdi:Retencion Base="1000.00" Impuesto="001" TipoFactor="Tasa" TasaOCuota="0.012500" Importe="12.50"/></cfdi:Retenciones></cfdi:Impuestos>
            </cfdi:Concepto>
            <cfdi:Concepto ClaveProdServ="50131700" Cantidad="1" Descripcion="Leche" ValorUnitario="200.00" Importe="200.00" ObjetoImp="02">
              <cfdi:Impuestos><cfdi:Traslados><cfdi:Traslado Base="200.00" Impuesto="002" TipoFactor="Exento"/></cfdi:Traslados></cfdi:Impuestos>
            </cfdi:Concepto>
            <cfdi:Concepto ClaveProdServ="84111506" Cantidad="1" Descripcion="Cuota" ValorUnitario="100.00" Importe="100.00" ObjetoImp="01"/>
          </cfdi:Conceptos>
          <cfdi:Complemento><tfd:TimbreFiscalDigital UUID="aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"/></cfdi:Complemento>
        </cfdi:Comprobante>
        """;

    private static HuellaFiscal Leer(string xml) => HuellaFiscal.Leer(Encoding.UTF8.GetBytes(xml.Trim()))!;

    [Fact]
    public void Lee_tasas_exento_no_objeto_y_retenciones()
    {
        var h = Leer(Factura);
        h.Uuid.ShouldBe("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");
        h.MetodoPago.ShouldBe("PUE");
        h.FormaPago.ShouldBe("03");
        h.IvaPorTasa["16"].ShouldBe((1000m, 160m));
        h.BaseExenta.ShouldBe(200m);
        h.BaseNoObjeto.ShouldBe(100m);
        h.IsrRetenido.ShouldBe(12.5m);
        h.TratamientosDeIva.ShouldBe(["16", "exento", "no_objeto"]);
        h.Proporcion.ShouldBe(76.92m);
        h.Conceptos.ShouldBe(3);
    }

    [Fact]
    public void Tasa_de_ocho_o_siete_se_etiqueta_por_su_porcentaje()
    {
        var h = Leer(Factura.Replace("0.160000", "0.080000").Replace("Importe=\"160.00\"", "Importe=\"80.00\""));
        h.IvaPorTasa.Keys.ShouldBe(["8"]);
        Leer(Factura.Replace("0.160000", "0.070000")).IvaPorTasa.Keys.ShouldBe(["7"]);
    }

    [Fact]
    public void Lo_que_no_es_cfdi_no_se_lee()
    {
        HuellaFiscal.Leer(Encoding.UTF8.GetBytes("<html/>")).ShouldBeNull();
        HuellaFiscal.Leer(Encoding.UTF8.GetBytes("no es xml")).ShouldBeNull();
    }

    [Fact]
    public void Emitida_o_recibida_segun_el_rfc_del_cliente()
    {
        var h = Leer(Factura);
        var emitida = BitacoraFiscalAppService.ADto(System.Guid.Empty, h, "AAA010101AAA");
        emitida.Sentido.ShouldBe("emitida");
        emitida.ContraparteRfc.ShouldBe("XAXX010101000");
        emitida.SerieFolio.ShouldBe("A-15");
        BitacoraFiscalAppService.ADto(System.Guid.Empty, h, "OTRO010101AAA").Sentido.ShouldBe("recibida");
        emitida.Tasas.Single().Iva.ShouldBe(160m);
    }
}
