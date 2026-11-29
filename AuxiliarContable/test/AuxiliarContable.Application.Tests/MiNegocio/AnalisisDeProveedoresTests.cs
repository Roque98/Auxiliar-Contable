using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AuxiliarContable.MiNegocio;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Proveedores;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los números del proveedor salen de sus pólizas: compras a crédito y de contado, pagos, días que tarda en pagarse,
/// antigüedad de lo que se le debe, qué tipo de compra es y su situación en la lista 69-B.
/// </summary>
public class AnalisisDeProveedoresTests
{
    private const string Ferreteria = "AAA010101AAA";
    private const string Renta = "BBB010101BBB";

    private static AnalisisDeProveedores.PolizaDelLibro P(string fecha, int numero, string concepto, string rfc, params (string Cuenta, decimal Debe, decimal Haber)[] movs) =>
        new(int.Parse(fecha[..4]) * 100 + int.Parse(fecha[5..7]), new PolizaContable
        {
            Tipo = "Diario", Numero = numero, Fecha = fecha, Concepto = concepto, Rfc = rfc,
            Movimientos = movs.Select(m => new MovimientoContable { Cuenta = m.Cuenta, Debe = m.Debe, Haber = m.Haber }).ToList(),
        });

    private static readonly List<AnalisisDeProveedores.PolizaDelLibro> Libro =
    [
        // Compra de mercancía a crédito el 10 de enero (1,000 + IVA)
        P("2026-01-10", 1, "Ferretería · tornillos", Ferreteria, ("115.01", 1000, 0), ("118.01", 160, 0), ("201.01", 0, 1160)),
        // Se paga el 9 de febrero: 30 días
        P("2026-02-09", 2, "Pago · Ferretería · transferencia", Ferreteria, ("201.01", 1160, 0), ("102.01", 0, 1160)),
        // Otra compra a crédito el 1 de marzo (2,000 + IVA) que sigue sin pagarse; y una de contado (gasto)
        P("2026-03-01", 3, "Ferretería · cemento", Ferreteria, ("115.01", 2000, 0), ("118.01", 320, 0), ("201.01", 0, 2320)),
        P("2026-03-15", 4, "Ferretería · escobas", Ferreteria, ("601.48", 500, 0), ("119.01", 80, 0), ("102.01", 0, 580)),
        // Renta de contado
        P("2026-03-05", 5, "Arrendadora · renta de marzo", Renta, ("603.01", 10000, 0), ("119.01", 1600, 0), ("102.01", 0, 11600)),
    ];

    [Fact]
    public void Compras_pagos_dias_y_antiguedad_de_un_proveedor()
    {
        var r = AnalisisDeProveedores.Calcular(Libro, 2026, 5, c => c.Split(" · ")[c.StartsWith("Pago") ? 1 : 0]);

        var f = r[Ferreteria];
        f.Nombre.ShouldBe("Ferretería");
        f.ComprasDelAnio.ShouldBe(3500m);           // sin IVA
        f.ACreditoDelAnio.ShouldBe(3000m);
        f.DeContadoDelAnio.ShouldBe(500m);
        f.PorcentajeACredito.ShouldBe(85.7m);
        f.Saldo.ShouldBe(2320m);
        f.DiasPromedioDePago.ShouldBe(30);
        f.PagadoEnElAnio.ShouldBe(1160m);
        f.Tipo.ShouldBe("insumo");                   // lo que más se le compra: inventario
        f.PorTipo["gasto"].ShouldBe(500m);

        // Al 31 de mayo, la compra del 1 de marzo tiene 91 días
        var antiguedad = AnalisisDeProveedores.Antiguedad(f, 2026, 5).ToDictionary(t => t.Tramo, t => t.Importe);
        antiguedad["Más de 90 días"].ShouldBe(2320m);
        antiguedad["0 a 30 días"].ShouldBe(0m);
        // Al 31 de marzo, 30 días
        AnalisisDeProveedores.Antiguedad(AnalisisDeProveedores.Calcular(Libro, 2026, 3, c => c)[Ferreteria], 2026, 3)
            .Single(t => t.Importe > 0).Tramo.ShouldBe("0 a 30 días");

        f.PorMes.Keys.ShouldBe([202601, 202602, 202603]);
        f.PorMes[202602].Pagos.ShouldBe(1160m);
        f.Operaciones.Select(o => o.Tipo).ShouldBe(["compra", "pago", "compra", "compra"]);

        var renta = r[Renta];
        (renta.Tipo, renta.Saldo, renta.DiasPromedioDePago, renta.PorcentajeACredito).ShouldBe(("gasto", 0m, (int?)null, 0m));
    }

    [Fact]
    public void Una_nota_de_credito_baja_el_saldo_pero_no_es_pago()
    {
        var libro = Libro.Take(1).Append(P("2026-01-20", 9, "Ferretería · nota de crédito", Ferreteria, ("201.01", 116, 0), ("115.01", 0, 100), ("118.01", 0, 16))).ToList();
        var f = AnalisisDeProveedores.Calcular(libro, 2026, 1, c => c)[Ferreteria];
        f.Saldo.ShouldBe(1044m);
        f.PagadoEnElAnio.ShouldBe(0m);
        f.DiasPromedioDePago.ShouldBeNull();
        f.Operaciones.Last().Tipo.ShouldBe("otro");
    }

    [Fact]
    public void Lee_la_lista_69B_como_la_publica_el_SAT()
    {
        var csv = new StringBuilder();
        csv.AppendLine("\"Información actualizada al 31 de diciembre de 2025; los listados son de carácter público\",,,");
        csv.AppendLine("Listado completo de contribuyentes (Artículo 69-B del CFF),,,,");
        csv.AppendLine("No,RFC,Nombre del Contribuyente,Situación del contribuyente,Número y fecha de oficio");
        for (var i = 1; i <= 1200; i++)
        {
            csv.AppendLine($"{i},XX{i:0000000000},\"EMPRESA {i}, S.A. DE C.V.\",{(i % 2 == 0 ? "Definitivo" : "Presunto")},500-05");
        }

        csv.AppendLine("1201,ZZZ010101ZZZ,\"NOMBRE CON\nSALTO\",Desvirtuado,500");
        // El mismo RFC dos veces (como en el listado real): cuenta el más grave
        csv.AppendLine("1202,XX0000000001,\"EMPRESA 1, S.A. DE C.V.\",Definitivo,500-05");
        var lista = new ListaSat69B();
        lista.Disponible.ShouldBeFalse();
        lista.Cargar(Encoding.Latin1.GetBytes(csv.ToString()), DateTime.UtcNow).ShouldBe(1202);
        lista.Buscar("XX0000000001")!.Situacion.ShouldBe("Definitivo");
        lista.Corte.ShouldBe("31 de diciembre de 2025");
        lista.Buscar(" xx0000000002 ")!.Situacion.ShouldBe("Definitivo");
        lista.Buscar("XX0000000001")!.Nombre.ShouldBe("EMPRESA 1, S.A. DE C.V.");
        lista.Buscar("ZZZ010101ZZZ")!.Situacion.ShouldBe("Desvirtuado");
        lista.Buscar("AAA010101AAA").ShouldBeNull();
        ListaSat69B.Significado("Definitivo").Nivel.ShouldBe("grave");

        // Un archivo cortado no borra la lista buena
        lista.Cargar(Encoding.Latin1.GetBytes("No,RFC\n1,AAA010101AAA,X,Definitivo"), DateTime.UtcNow).ShouldBe(1);
        lista.Total.ShouldBe(1201);
    }
}
