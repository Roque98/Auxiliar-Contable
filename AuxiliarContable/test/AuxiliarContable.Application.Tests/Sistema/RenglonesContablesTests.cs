using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Sistema;

public class RenglonesContablesTests
{
    [Fact]
    public void Aplana_cada_cargo_y_abono_con_los_datos_de_su_poliza()
    {
        const string json = """
        {"Polizas":[{"Operacion":"op-1","Tipo":"Egresos","Numero":3,"Fecha":"2026-05-10","Concepto":"Renta","Uuid":"ABC","Rfc":"XAXX010101000",
          "Movimientos":[{"Cuenta":"601-01","Nombre":"Renta","Debe":1000,"Haber":0},{"Cuenta":"102-01","Nombre":"Bancos","Debe":0,"Haber":1000}]}]}
        """;
        var r = BitacoraFiscalAppService.Renglones(5, json).ToList();
        r.Count.ShouldBe(2);
        r[0].Cuenta.ShouldBe("601-01");
        r[0].Numero.ShouldBe(3);
        r[0].Operacion.ShouldBe("op-1");
        r[1].Haber.ShouldBe(1000);
        r.All(x => x.Mes == 5 && x.Uuid == "ABC" && x.Tipo == "Egresos").ShouldBeTrue();
    }

    [Fact]
    public void Json_danado_no_truena()
    {
        BitacoraFiscalAppService.Renglones(1, "{no").ShouldBeEmpty();
    }
}
