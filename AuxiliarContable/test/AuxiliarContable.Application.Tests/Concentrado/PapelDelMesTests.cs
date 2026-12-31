using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.MotorFiscal;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Concentrado;

/// <summary>El papel del mes como en Excel: facturado, cobranza, no cobrado; recibido, deducible, no deducible.</summary>
public class PapelDelMesTests
{
    private static FacturaDelCalculo F(string uuid, string fecha, decimal @base, string estado, string tipo = "Ingreso", Dictionary<string, decimal>? marzo = null) => new()
    {
        Uuid = uuid, Fecha = fecha, Base = @base, Estado = estado, Tipo = tipo,
        PorMes = marzo == null ? [] : new() { ["2027-03"] = marzo },
    };

    [Fact]
    public void Separa_lo_facturado_lo_cobrado_y_lo_no_cobrado()
    {
        var d = new DetalleDelCalculo
        {
            Clase = "pf",
            Ingresos =
            [
                F("A", "2027-03-02", 100, "cobrada", marzo: new() { ["base"] = 100 }),
                F("B", "2027-03-10", 200, "por_cobrar"),
                F("C", "2027-01-15", 50, "cobrada", marzo: new() { ["base"] = 50 }),
            ],
            Deducciones =
            [
                F("G", "2027-03-05", 80, "considerada", "Ingreso", new() { ["deducible"] = 80 }),
                F("H", "2027-03-06", 30, "no_considerada"),
            ],
        };
        var dto = new PapelDelMesDto();
        ConcentradoAppService.PapelDelMes(dto, d, 2027, 3);

        decimal I(string clave) => dto.Ingresos.Single(g => g.Clave == clave).Importe;
        decimal E(string clave) => dto.Egresos.Single(g => g.Clave == clave).Importe;
        I("facturados").ShouldBe(300m);
        I("cobranza_mes").ShouldBe(100m);
        I("cobranza_anterior").ShouldBe(50m);
        I("no_cobrados").ShouldBe(200m);
        I("calculo").ShouldBe(150m);
        E("recibidos").ShouldBe(110m);
        E("deducibles").ShouldBe(80m);
        E("no_deducibles").ShouldBe(30m);
    }
}
