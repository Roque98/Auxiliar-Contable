using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AuxiliarContable.Proveedores;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El precio de cada producto: se lee de los conceptos del CFDI, se compara entre proveedores (y lo que se habría
/// ahorrado con el mejor) y contra lo que pagan otros clientes, solo si son al menos cinco, ninguno pesa más de la mitad
/// y sin decir quiénes.
/// </summary>
public class AnalisisDePreciosTests
{
    private static readonly Guid Yo = Guid.NewGuid();

    private static AnalisisDePrecios.Linea L(string rfc, string fecha, decimal cantidad, decimal precio, string clave = "31161500", string desc = "Tornillo",
        Guid? org = null) =>
        new(org ?? Yo, rfc, rfc == "AAA010101AAA" ? "Ferretería A" : "Ferretería B", DateOnly.Parse(fecha), clave, "H87", "Pieza", desc, cantidad, precio);

    [Fact]
    public void Lee_los_conceptos_con_cantidad_y_precio()
    {
        var xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0"
              Fecha="2026-10-05T10:00:00" TipoDeComprobante="I" Moneda="USD" TipoCambio="18.50" Total="116.00">
              <cfdi:Emisor Rfc="aaa010101aaa" Nombre="FERRETERIA A"/><cfdi:Receptor Rfc="BBB010101BBB" Nombre="TIENDA"/>
              <cfdi:Conceptos>
                <cfdi:Concepto ClaveProdServ="31161500" ClaveUnidad="H87" Unidad="Pieza" Descripcion="Tornillo" Cantidad="10" ValorUnitario="10" Importe="100" Descuento="10">
                  <cfdi:Impuestos><cfdi:Traslados><cfdi:Traslado Base="90" Impuesto="002" TasaOCuota="0.160000" Importe="14.40"/></cfdi:Traslados></cfdi:Impuestos>
                </cfdi:Concepto>
              </cfdi:Conceptos>
              <cfdi:Complemento><tfd:TimbreFiscalDigital UUID="7a9619ff-8b86-d011-b42d-00c04fc964ff"/></cfdi:Complemento>
            </cfdi:Comprobante>
            """;
        var (c, conceptos) = RenglonesDelCfdi.Leer(Encoding.UTF8.GetBytes(xml.Trim()))!.Value;
        (c.EmisorRfc, c.ReceptorRfc, c.Tipo, c.Moneda, c.TipoDeCambio, c.Fecha, c.Uuid)
            .ShouldBe(("AAA010101AAA", "BBB010101BBB", "I", "USD", 18.50m, new DateOnly(2026, 10, 5), "7A9619FF-8B86-D011-B42D-00C04FC964FF"));
        var r = conceptos.ShouldHaveSingleItem();
        (r.ClaveProdServ, r.ClaveUnidad, r.Cantidad, r.ValorUnitario, r.Importe, r.Descuento).ShouldBe(("31161500", "H87", 10m, 10m, 100m, 10m));
        // (100 − 10) / 10 × 18.50 = 166.50 pesos por pieza
        new RenglonDeCfdi(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), c, r).PrecioNeto.ShouldBe(166.50m);
    }

    [Fact]
    public void Compara_proveedores_y_dice_cuanto_se_habria_ahorrado()
    {
        var propias = new List<AnalisisDePrecios.Linea>
        {
            L("AAA010101AAA", "2026-01-10", 100, 10m),
            L("AAA010101AAA", "2026-06-10", 100, 12m),       // subió 20 %
            L("BBB010101BBB", "2026-03-10", 50, 9m),          // el otro proveedor lo da más barato
            L("CCC010101CCC", "2026-03-10", 1, 500m, "01010101", "Servicio de pintura"),
            L("CCC010101CCC", "2026-04-10", 1, 300m, "01010101", "Flete local"),
        };
        var productos = AnalisisDePrecios.Calcular(propias, []);

        var tornillo = productos.Single(p => p.Clave == "31161500");
        tornillo.Cantidad.ShouldBe(250m);
        tornillo.Promedio.ShouldBe(10.6m);                    // (1000 + 1200 + 450) / 250
        (tornillo.Primero, tornillo.Ultimo).ShouldBe((10m, 12m));
        tornillo.Proveedores.Select(p => (p.Rfc, p.Promedio)).ShouldBe([("BBB010101BBB", 9m), ("AAA010101AAA", 11m)]);
        tornillo.AhorroPosible.ShouldBe(400m);                // (11 − 9) × 200
        tornillo.Referencia.ShouldBeNull();

        // Con la clave genérica no se juntan cosas distintas: cuenta la descripción
        productos.Count(p => p.Clave == "01010101").ShouldBe(2);
    }

    [Fact]
    public void La_referencia_de_otros_clientes_solo_con_cinco_o_mas_y_por_cliente()
    {
        var propias = new List<AnalisisDePrecios.Linea> { L("AAA010101AAA", "2026-05-10", 10, 15m) };
        List<AnalisisDePrecios.Linea> Otros(params (decimal Cantidad, decimal Precio)[] compras) =>
            compras.Select(c => L("X", "2026-05-01", c.Cantidad, c.Precio, org: Guid.NewGuid())).ToList();

        // Cuatro no bastan: con tan pocos se podría adivinar quién es quién
        AnalisisDePrecios.Calcular(propias, Otros((10, 10m), (10, 11m), (10, 12m), (10, 13m))).Single().Referencia.ShouldBeNull();

        // Cinco, cada uno pesa como uno aunque compre distinto: la mediana es la de los promedios de cada cliente
        var r = AnalisisDePrecios.Calcular(propias, Otros((10, 10m), (10, 11m), (30, 12m), (10, 13m), (10, 14m))).Single().Referencia!;
        (r.Clientes, r.Mediana, r.P25, r.P75).ShouldBe((5, 12m, 11m, 13m));
    }

    [Fact]
    public void Sin_referencia_si_un_cliente_compra_mas_de_la_mitad_del_grupo()
    {
        var propias = new List<AnalisisDePrecios.Linea> { L("AAA010101AAA", "2026-05-10", 10, 15m) };
        var otros = new[] { (10m, 10m), (10m, 11m), (10m, 12m), (10m, 13m), (10_000m, 14m) }
            .Select(c => L("X", "2026-05-01", c.Item1, c.Item2, org: Guid.NewGuid())).ToList();
        // El quinto es casi todo el importe: la cifra lo retrataría a él
        AnalisisDePrecios.Calcular(propias, otros).Single().Referencia.ShouldBeNull();
    }
}
