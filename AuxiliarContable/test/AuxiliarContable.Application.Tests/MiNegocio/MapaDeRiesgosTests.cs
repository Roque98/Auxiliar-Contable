using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>El semáforo de riesgos del cliente, armado con lo que ya miden las pestañas.</summary>
public class MapaDeRiesgosTests
{
    private static MapaDeRiesgos.Entrada Sano() => new()
    {
        HayContabilidad = true, HayProyeccion = true, Saldo = 100_000m, DiasDeEfectivo = 90, UtilidadDeOperacionMensual = 50_000m,
        Clientes = new(800m, 15m, "CLIENTE A"), Proveedores = new(900m, 20m, "PROVEEDOR A"), VentasDelAnio = 1_000_000m, Seguros = 1,
    };

    [Fact]
    public void Un_negocio_sano_sale_en_verde()
    {
        var m = MapaDeRiesgos.Armar(Sano());
        m.ShouldAllBe(r => r.Nivel == MapaDeRiesgos.Verde);
        m.Select(r => r.Clave).ShouldBe(["F1", "F2", "F3a", "F3b", "F4", "F5", "C1", "C2", "N3b", "N5a"], ignoreOrder: true);
    }

    [Fact]
    public void Lo_rojo_va_primero_con_su_senal()
    {
        var m = MapaDeRiesgos.Armar(new()
        {
            HayContabilidad = true, HayProyeccion = true, Saldo = 10_000m, EnRojoNormal = new DateOnly(2027, 1, 7),
            UtilidadDeOperacionMensual = -5_000m, Clientes = new(6_000m, 75m, "CLIENTE A"), Proveedores = new(2_000m, 35m, "PROVEEDOR A"),
            VentasDelAnio = 100_000m, SensibilidadCambiaria = -8_000m, Moneda = "USD", Proveedores69BGrave = 1,
            PorCobrar = 50_000m, PorCobrarVencido = 30_000m, PosiblesDuplicados = 2, Recurrentes = 1, RecurrentesAlAnio = 120_000m,
            VentasReales = AnalisisDeVentasReales.Cayendo, CrecimientoReal = -4.8m, CrecimientoNominal = 0m,
            PermisosCubierto = true, PermisosVencidos = 1, Hoy = new DateOnly(2026, 12, 3),
            GobiernoPorcentaje = 40m, GobiernoDias = 95, GobiernoPlazo = 24, GobiernoVencido = 100_000m,
        });
        m.Where(r => r.Nivel == MapaDeRiesgos.Rojo).Select(r => r.Clave).ShouldBe(["F1", "F2", "F3a", "F3c", "F4", "F5", "C1", "N8", "N6b"], ignoreOrder: true);
        m.Single(r => r.Clave == "N8").Senal.ShouldContain("-4.8 %");
        m.Take(9).ShouldAllBe(r => r.Nivel == MapaDeRiesgos.Rojo);
        m.Single(r => r.Clave == "F3b").Nivel.ShouldBe(MapaDeRiesgos.Ambar);       // el principal pasa del 30 %
        m.Single(r => r.Clave == "N5a").Nivel.ShouldBe(MapaDeRiesgos.Ambar);       // sin seguros
        m.Single(r => r.Clave == "N6d").Senal.ShouldContain("120,000");
        m.Single(r => r.Clave == "F1").Senal.ShouldContain("07/01/2027");
    }

    [Fact]
    public void Sin_contabilidad_dice_que_faltan_datos()
    {
        var m = MapaDeRiesgos.Armar(new());
        m.Single(r => r.Clave == "F1").Nivel.ShouldBe(MapaDeRiesgos.SinDatos);
        m.Single(r => r.Clave == "F2").Nivel.ShouldBe(MapaDeRiesgos.SinDatos);
        m.Last().Nivel.ShouldBe(MapaDeRiesgos.SinDatos);
    }
}
