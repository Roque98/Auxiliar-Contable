using System;
using System.Linq;
using AuxiliarContable.MiNegocio;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Entes;

/// <summary>«Walmart: 50 % proveedor, 45 % gasto, 5 % activo» (Excel «Para claudio», 30-dic-2026).</summary>
public class ArmadoDeEntesTests
{
    [Fact]
    public void Un_mismo_rfc_que_vende_y_compra_es_un_solo_ente_con_los_dos_papeles()
    {
        var proveedor = new ProveedorResumenDto
        {
            Rfc = "WAL9709244W4", Nombre = "WAL MART", ComprasDelAnio = 1000, Saldo = 200,
            Mezcla = [new() { Tipo = "insumo", Porcentaje = 50 }, new() { Tipo = "gasto", Porcentaje = 45 }, new() { Tipo = "activo_fijo", Porcentaje = 5 }],
        };
        var cliente = new ClienteResumenDto { Rfc = "WAL9709244W4", Nombre = "WAL MART", VentasDelAnio = 300 };

        var entes = ArmadoDeEntes.Armar([proveedor], [cliente], [], []);

        var e = entes.ShouldHaveSingleItem();
        e.Papeles.ShouldBe(["proveedor", "cliente", "le_debes"]);
        e.Mezcla.Select(m => m.Porcentaje).ShouldBe([50m, 45m, 5m]);
    }

    [Fact]
    public void Sin_polizas_lo_facturado_da_compras_y_lo_que_mas_se_le_compra()
    {
        var renglones = new[]
        {
            new ArmadoDeEntes.Renglon("HDE930101AB1", "HOME DEPOT", true, "Martillo", 300, "d1"),
            new ArmadoDeEntes.Renglon("HDE930101AB1", "HOME DEPOT", true, "Taladro", 1200, "d2"),
            new ArmadoDeEntes.Renglon("HDE930101AB1", "HOME DEPOT", true, "Martillo", 300, "d3"),
        };

        var e = ArmadoDeEntes.Armar([], [], renglones, []).ShouldHaveSingleItem();

        e.ComprasDelAnio.ShouldBe(1800);
        e.Facturas.ShouldBe(3);
        e.LoQueSeLeCompra.ShouldBe(["Taladro", "Martillo"]);
        e.Papeles.ShouldBe(["proveedor"]);
    }

    [Fact]
    public void El_publico_en_general_no_es_un_ente_y_lo_guardado_completa_los_datos()
    {
        var guardado = new Ente(Guid.NewGuid(), Guid.NewGuid(), "pem840212xy1", "PEMEX", Ente.Manual);
        guardado.CambiarDatos("PEMEX", "Gasolinera Centro", null, "62000", null, null, "https://facturacion.example", null);
        var renglones = new[] { new ArmadoDeEntes.Renglon("XAXX010101000", "PUBLICO EN GENERAL", false, "Venta", 50, "d1") };

        var e = ArmadoDeEntes.Armar([], [], renglones, [guardado]).ShouldHaveSingleItem();

        e.Rfc.ShouldBe("PEM840212XY1");
        e.LigaDeFacturacion.ShouldBe("https://facturacion.example");
        e.Papeles.ShouldBeEmpty();
    }
}
