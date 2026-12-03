using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>Los seguros que se pagan, por ramo y aseguradora, desde la clave SAT de las facturas recibidas.</summary>
public class AnalisisDeSegurosTests
{
    private static AnalisisDeSeguros.Renglon R(string clave, string rfc, string fecha, string uuid, decimal importe) =>
        new(clave, rfc, "Aseguradora " + rfc[..3], DateOnly.Parse(fecha), uuid, importe);

    [Fact]
    public void Agrupa_por_ramo_y_aseguradora_y_deja_fuera_lo_que_no_es_seguro()
    {
        var s = AnalisisDeSeguros.Calcular(
        [
            R("84131501", "SEG010101AAA", "2026-02-01", "U1", 6000m),
            R("84131501", "SEG010101AAA", "2026-08-01", "U2", 6000m),   // segunda parcialidad
            R("84131607", "SEG010101AAA", "2026-02-01", "U1", 2500m),   // RC en la misma factura
            R("84131699", "OTR010101BBB", "2026-03-01", "U3", 900m),    // clave de personas sin nombre propio
            R("31161500", "FER010101CCC", "2026-03-01", "U4", 900m),    // tornillos: no es seguro
        ]);
        s.Select(x => (x.Ramo, x.Pagado, x.Facturas)).ShouldBe(
        [
            ("Edificio o contenidos (daños, incendio)", 12000m, 2),
            ("Responsabilidad civil", 2500m, 1),
            ("Otros seguros de personas", 900m, 1),
        ]);
        s[0].UltimoPago.ShouldBe(new DateOnly(2026, 8, 1));
    }

    [Fact]
    public void Sin_seguros_la_lista_queda_vacia() => AnalisisDeSeguros.Calcular([R("31161500", "FER010101CCC", "2026-03-01", "U4", 900m)]).ShouldBeEmpty();
}
