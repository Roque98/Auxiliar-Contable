using System;
using AuxiliarContable.Establecimientos;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace AuxiliarContable.Personal;

public class EstablecimientoTests
{
    private static Establecimiento Nuevo() => new(Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public void Se_describe_con_sus_datos_limpios()
    {
        var e = Nuevo();
        e.Describir("  Sucursal centro ", "sucursal", " Av. Morelos 10 ", "62000", "Cuernavaca", "Morelos", new DateTime(2026, 3, 1), null, false, " ");
        e.Nombre.ShouldBe("Sucursal centro");
        e.Domicilio.ShouldBe("Av. Morelos 10");
        e.Notas.ShouldBeNull();
    }

    [Theory]
    [InlineData("tienda", "62000")]
    [InlineData("sucursal", "6200")]
    [InlineData("sucursal", "62A00")]
    public void Rechaza_tipo_o_codigo_postal_invalidos(string tipo, string cp) =>
        Should.Throw<UserFriendlyException>(() => Nuevo().Describir("X", tipo, null, cp, null, null, null, null, false, null));

    [Fact]
    public void El_cierre_no_va_antes_de_la_apertura() =>
        Should.Throw<UserFriendlyException>(() =>
            Nuevo().Describir("X", "bodega", null, null, null, null, new DateTime(2026, 5, 1), new DateTime(2026, 4, 1), true, null));
}
