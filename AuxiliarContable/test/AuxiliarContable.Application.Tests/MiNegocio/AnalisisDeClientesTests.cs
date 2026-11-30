using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los números de cada cliente del negocio salen de sus pólizas: ventas a crédito y de contado, cobros, días que tarda en
/// pagar y antigüedad de lo que debe. Y una venta nunca cuenta como compra a un proveedor.
/// </summary>
public class AnalisisDeClientesTests
{
    private const string Cliente = "CCC010101CCC";

    private static AnalisisDeProveedores.PolizaDelLibro P(string fecha, int numero, string concepto, string rfc, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(int.Parse(fecha[..4]) * 100 + int.Parse(fecha[5..7]), new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = fecha, Concepto = concepto, Rfc = rfc,
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static readonly AnalisisDeProveedores.PolizaDelLibro[] Libro =
    [
        // Venta a crédito el 5 de enero (10,000 + IVA), con su costo
        P("2026-01-05", 1, "Constructora · venta", Cliente, ("105.01", 11600, 0), ("401.01", 0, 10000), ("209.01", 0, 1600), ("501.01", 6000, 0), ("115.01", 0, 6000)),
        // Cobra la mitad el 4 de febrero (30 días) y la otra mitad el 6 de marzo (60 días)
        P("2026-02-04", 2, "Cobro · Constructora", Cliente, ("102.01", 5800, 0), ("105.01", 0, 5800)),
        P("2026-03-06", 3, "Cobro · Constructora", Cliente, ("102.01", 5800, 0), ("105.01", 0, 5800)),
        // Otra venta a crédito el 1 de febrero que no ha pagado; y una de contado
        P("2026-02-01", 4, "Constructora · venta", Cliente, ("105.01", 2320, 0), ("401.01", 0, 2000), ("209.01", 0, 320)),
        P("2026-03-10", 5, "Constructora · venta de mostrador", Cliente, ("102.01", 1160, 0), ("401.01", 0, 1000), ("209.01", 0, 160)),
    ];

    [Fact]
    public void Ventas_cobros_dias_y_cartera_vencida()
    {
        var c = AnalisisDeClientes.Calcular(Libro, 2026, 6, x => x.Split(" · ")[0])[Cliente];
        c.Nombre.ShouldBe("Constructora");
        c.VentasDelAnio.ShouldBe(13000m);
        (c.ACreditoDelAnio, c.DeContadoDelAnio).ShouldBe((12000m, 1000m));
        c.CobradoEnElAnio.ShouldBe(11600m);
        c.Saldo.ShouldBe(2320m);
        c.DiasPromedioDeCobro.ShouldBe(45);                  // mitad a 30 y mitad a 60 días
        // Al 30 de junio la venta del 1 de febrero lleva 149 días
        AnalisisDeClientes.Antiguedad(c, 2026, 6).Last().ShouldBe(("Más de 90 días", 2320m));
        c.Operaciones.Select(o => o.Tipo).ShouldBe(["venta", "venta", "cobro", "cobro", "venta"]);
    }

    [Fact]
    public void Una_venta_no_es_compra_a_un_proveedor()
    {
        // Antes, el cargo a clientes (105) y al costo (501) de una venta contaban como «compra» al cliente
        AnalisisDeProveedores.Calcular(Libro, 2026, 6, x => x).ContainsKey(Cliente).ShouldBeFalse();
        AnalisisDeProveedores.TipoDeCuenta("105.01").ShouldBeNull();
        AnalisisDeProveedores.TipoDeCuenta("115.01").ShouldBe("insumo");
    }
}
