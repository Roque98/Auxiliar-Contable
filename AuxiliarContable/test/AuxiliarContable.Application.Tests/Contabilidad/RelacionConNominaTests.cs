using AuxiliarContable.Contabilidad;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Contabilidad;

public class RelacionConNominaTests
{
    private static readonly string[] Trabajadores = ["María López Pérez"];

    [Theory]
    [InlineData("Pago de nómina quincena 1", null)]
    [InlineData("Cuotas IMSS diciembre", "Instituto Mexicano del Seguro Social")]
    [InlineData("Transferencia", "MARIA LOPEZ PEREZ")]
    [InlineData("Aguinaldo", null)]
    public void Se_ve_relacion_con_nomina(string descripcion, string? contraparte) =>
        RelacionConNomina.Tiene(descripcion, contraparte, Trabajadores).ShouldBeTrue();

    [Theory]
    [InlineData("Compra de mercancía", "Walmart")]
    [InlineData("Papel suave", "Office Depot")]
    public void Lo_demas_no_tiene_que_ver(string descripcion, string? contraparte) =>
        RelacionConNomina.Tiene(descripcion, contraparte, Trabajadores).ShouldBeFalse();
}
