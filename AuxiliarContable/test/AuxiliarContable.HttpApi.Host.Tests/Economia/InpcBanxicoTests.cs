using AuxiliarContable.Economia;
using Shouldly;
using Xunit;

namespace AuxiliarContable;

/// <summary>La respuesta de la API SIE de Banxico (serie SP1) a índices por mes.</summary>
public class InpcBanxicoTests
{
    [Fact]
    public void Lee_los_meses_y_salta_lo_no_existente()
    {
        var d = InpcBanxico.Leer("""{"bmx":{"series":[{"idSerie":"SP1","titulo":"Índice Nacional de Precios al Consumidor","datos":[{"fecha":"01/10/2026","dato":"141.708"},{"fecha":"01/11/2026","dato":"142.155"},{"fecha":"01/12/2026","dato":"N/E"}]}]}}""");
        d.Count.ShouldBe(2);
        (d[202610], d[202611]).ShouldBe((141.708m, 142.155m));
    }

    [Fact]
    public void Sin_series_no_hay_datos() => InpcBanxico.Leer("""{"error":"token"}""").ShouldBeEmpty();
}
