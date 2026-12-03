using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Facturas de compra posiblemente repetidas: mismo proveedor, mismo importe, a pocos días y folio distinto.</summary>
public class AnalisisDeDuplicadosTests
{
    private static AnalisisDeDuplicados.Factura F(string uuid, string rfc, string fecha, decimal importe) =>
        new(uuid, rfc, "Proveedor " + rfc, DateOnly.Parse(fecha), importe);

    [Fact]
    public void Mismo_proveedor_mismo_importe_a_pocos_dias()
    {
        var pares = AnalisisDeDuplicados.Buscar(
        [
            F("A1", "AAA010101AAA", "2026-11-03", 12500m),
            F("A2", "aaa010101aaa", "2026-11-06", 12500m),    // tres días después: posible duplicado
            F("A3", "AAA010101AAA", "2026-12-03", 12500m),    // un mes después: es la compra del mes siguiente
            F("B1", "BBB010101BBB", "2026-11-04", 12500m),    // otro proveedor
            F("A4", "AAA010101AAA", "2026-11-05", 12500.01m), // otro importe
        ]);
        var p = pares.ShouldHaveSingleItem();
        (p.Primera.Uuid, p.Segunda.Uuid).ShouldBe(("A1", "A2"));
    }

    [Fact]
    public void El_mismo_folio_dos_veces_o_importes_chicos_no_cuentan()
    {
        AnalisisDeDuplicados.Buscar(
        [
            F("A1", "AAA010101AAA", "2026-11-03", 12500m),
            F("a1", "AAA010101AAA", "2026-11-03", 12500m),    // el mismo XML subido dos veces no es compra doble
            F("C1", "CCC010101CCC", "2026-11-03", 120m),
            F("C2", "CCC010101CCC", "2026-11-04", 120m),      // menos de 500: ruido (cafés, casetas)
        ]).ShouldBeEmpty();
    }
}
