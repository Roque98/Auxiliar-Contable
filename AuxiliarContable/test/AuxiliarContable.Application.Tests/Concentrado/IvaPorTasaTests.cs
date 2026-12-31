using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.Sistema;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Concentrado;

/// <summary>Lo cobrado y pagado por tasa de IVA, repartido como trae el XML, y la proporción del art. 5o-V LIVA.</summary>
public class IvaPorTasaTests
{
    private static HuellaFiscal Huella(decimal b16, decimal exento, decimal b0 = 0) => new()
    {
        IvaPorTasa = new Dictionary<string, (decimal Base, decimal Iva)> { ["16"] = (b16, b16 * 0.16m) }
            .Concat(b0 > 0 ? new Dictionary<string, (decimal, decimal)> { ["0"] = (b0, 0m) } : [])
            .ToDictionary(x => x.Key, x => x.Value),
        BaseExenta = exento,
    };

    [Fact]
    public void Reparte_lo_cobrado_entre_tasas_en_la_proporcion_del_xml()
    {
        // Factura de 1,000 (600 al 16 % y 400 exento) cobrada a la mitad: 300 y 200.
        var r = ConcentradoAppService.PorTasa([(500m, Huella(600, 400)), (100m, null)]);
        r.Select(x => x.Tasa).ShouldBe(["16", "exento", "sin_xml"]);
        r[0].Base.ShouldBe(300m);
        r[0].Iva.ShouldBe(48m);
        r[1].Base.ShouldBe(200m);
        r[2].Base.ShouldBe(100m);
    }

    [Fact]
    public void La_proporcion_cuenta_la_tasa_cero_como_gravada_y_deja_fuera_lo_no_objeto()
    {
        var r = ConcentradoAppService.PorTasa([(1000m, Huella(500, 250, 250))]);
        var (p, _) = ConcentradoAppService.Proporcion(r);
        p.ShouldBe(75m);
        ConcentradoAppService.Proporcion([]).Proporcion.ShouldBeNull();
    }
}
