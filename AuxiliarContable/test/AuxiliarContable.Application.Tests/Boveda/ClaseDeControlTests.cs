using Shouldly;
using Xunit;

namespace AuxiliarContable.Boveda;

public class ClaseDeControlTests
{
    [Theory]
    [InlineData("nota_de_compra", "x.pdf", "application/pdf", "nota_de_compra")]
    [InlineData("voucher_de_tarjeta", "x.jpg", "image/jpeg", "recibo")]
    [InlineData(null, "Contrato arrendamiento.pdf", "application/pdf", "contrato")]
    [InlineData(null, "ventas del día.xlsx", "application/vnd.ms-excel", "reporte")]
    [InlineData(null, "IMG_2031.jpg", "image/jpeg", "ticket")]
    [InlineData(null, "ticket-oxxo.pdf", "application/pdf", "ticket_digital")]
    [InlineData("", "algo.pdf", "application/pdf", "otro")]
    public void Propone_que_es_con_lo_leido_o_con_el_archivo(string? leido, string nombre, string mime, string esperado)
    {
        ClaseDeControlAppService.Detectar(leido, nombre, mime).ShouldBe(esperado);
    }
}
