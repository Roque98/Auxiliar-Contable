using System;
using Shouldly;
using Xunit;
using static AuxiliarContable.Permisos.CalendarioDePermisos;

namespace AuxiliarContable.Permisos;

/// <summary>Vencimientos y avisos del calendario de permisos.</summary>
public class CalendarioDePermisosTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 3);

    private static Registro R(string clave, string? vence, bool atendida = false) =>
        new() { Id = clave, Clave = clave, Nombre = "Permiso " + clave, Vence = vence is null ? null : DateOnly.Parse(vence), Atendida = atendida };

    [Fact]
    public void Estado_por_fecha()
    {
        Estado(R("M-FUNC", "2026-12-01"), Hoy).ShouldBe(Vencido);
        Estado(R("M-FUNC", "2027-01-20"), Hoy).ShouldBe(PorVencer);
        Estado(R("M-FUNC", "2027-06-30"), Hoy).ShouldBe(Vigente);
        Estado(R("M-FUNC", null), Hoy).ShouldBe(SinFecha);
        Estado(R(Multa, "2026-11-25"), Hoy).ShouldBe(PorVencer);       // recurso hasta el 10-dic
        Estado(R(Multa, "2026-11-25", atendida: true), Hoy).ShouldBe(Vigente);
    }

    [Fact]
    public void Avisos_por_tramo_y_el_alcohol_desde_marzo()
    {
        var e = new Expediente { Registros = [R("M-FUNC", "2026-12-20"), R("M-PC", "2027-01-25"), R("M-SUELO", "2027-09-01"), R(Multa, "2026-11-30")] };
        var a = Avisos(e, "Tienda", Hoy, compraAlcohol: true, tieneLicenciaDeAlcohol: false);
        a.ShouldContain(x => x.Titulo.Contains("vence en menos de 30 días"));
        a.ShouldContain(x => x.Titulo.Contains("vence en menos de 60 días"));
        a.ShouldContain(x => x.Titulo.StartsWith("Multa o sello"));
        a.ShouldNotContain(x => x.Titulo.Contains("M-SUELO"));
        a.ShouldContain(x => x.Titulo.StartsWith("Compras alcohol"));          // diciembre: ya pasó el 1 de marzo

        Avisos(e, "Tienda", new DateOnly(2027, 1, 5), true, false).ShouldContain(x => x.Titulo.StartsWith("Refrendos del primer bimestre 2027"));
        Avisos(e, "Tienda", new DateOnly(2027, 2, 10), true, false).ShouldNotContain(x => x.Titulo.StartsWith("Compras alcohol")); // antes de marzo
    }

    [Fact]
    public void Ida_y_vuelta_en_json()
    {
        var e = new Expediente { Giro = "BAR", Municipio = "17007", Registros = [R("M-ALC", "2027-03-01")] };
        var otra = Leer(Escribir(e));
        (otra.Giro, otra.Municipio, otra.Registros[0].Vence).ShouldBe(("BAR", "17007", new DateOnly(2027, 3, 1)));
        Leer("no es json").Registros.ShouldBeEmpty();
    }
}
