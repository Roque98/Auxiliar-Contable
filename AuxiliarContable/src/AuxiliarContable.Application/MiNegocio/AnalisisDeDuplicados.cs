using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Facturas de compra que podrían estar repetidas (sin IA): del mismo proveedor, por el mismo importe (al centavo) y con
/// fechas a no más de <see cref="DiasDeVentana"/> días, con folio fiscal distinto. No acusa a nadie: puede ser una compra
/// legítima que se repite. Sirve para revisar antes de pagar dos veces o deducir dos veces lo mismo (la prueba de pagos
/// duplicados es de las que más fraudes detecta en empresas chicas).
/// </summary>
public static class AnalisisDeDuplicados
{
    public const int DiasDeVentana = 7;
    public const decimal ImporteMinimo = 500m;

    public sealed record Factura(string Uuid, string EmisorRfc, string EmisorNombre, DateOnly Fecha, decimal Importe);

    public sealed record Par(Factura Primera, Factura Segunda);

    public static List<Par> Buscar(IEnumerable<Factura> facturas)
    {
        var pares = new List<Par>();
        foreach (var g in facturas.Where(f => f.Importe >= ImporteMinimo && f.Uuid.Length > 0)
                     .DistinctBy(f => f.Uuid.ToUpperInvariant())
                     .GroupBy(f => (f.EmisorRfc.ToUpperInvariant(), Math.Round(f.Importe, 2))))
        {
            var lista = g.OrderBy(f => f.Fecha).ToList();
            for (var i = 0; i < lista.Count - 1; i++)
            {
                if (lista[i + 1].Fecha.DayNumber - lista[i].Fecha.DayNumber <= DiasDeVentana)
                {
                    pares.Add(new Par(lista[i], lista[i + 1]));
                }
            }
        }

        return pares.OrderByDescending(p => p.Segunda.Fecha).ThenByDescending(p => p.Primera.Importe).ToList();
    }
}
