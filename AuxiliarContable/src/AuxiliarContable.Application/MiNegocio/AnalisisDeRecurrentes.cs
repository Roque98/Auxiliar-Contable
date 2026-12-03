using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Gastos que se repiten cada mes con el mismo proveedor y casi por lo mismo (sin IA): renta, mantenimiento, vigilancia,
/// limpieza, software, asesorías. Una relación así casi siempre es un contrato, escrito o no; conviene tenerlo por escrito
/// (precio, plazo, aumentos, penas, quién responde) y saber cuánto compromete al año. El CFDI solo sirve para sospechar que
/// hay contrato; el papel lo aporta el cliente.
/// </summary>
public static class AnalisisDeRecurrentes
{
    /// <summary>Meses con un importe parecido para considerarlo recurrente.</summary>
    public const int MesesMinimos = 3;

    /// <summary>Qué tanto puede alejarse un mes del importe típico (mediana) y seguir contando como «el mismo».</summary>
    public const decimal Tolerancia = 0.10m;

    public const decimal ImporteMinimo = 500m;

    public sealed record Factura(string EmisorRfc, string EmisorNombre, DateOnly Fecha, decimal Importe, string Concepto);

    public sealed record Recurrente(string Rfc, string Nombre, int Meses, decimal ImporteTipico, decimal TotalDelPeriodo,
        string PrimerMes, string UltimoMes, string Concepto);

    public static List<Recurrente> Buscar(IEnumerable<Factura> facturas)
    {
        var res = new List<Recurrente>();
        foreach (var g in facturas.Where(f => f.Importe > 0).GroupBy(f => f.EmisorRfc.ToUpperInvariant()))
        {
            var porMes = g.GroupBy(f => (f.Fecha.Year, f.Fecha.Month)).Select(m => (Mes: m.Key, Importe: m.Sum(f => f.Importe))).ToList();
            if (porMes.Count < MesesMinimos)
            {
                continue;
            }

            var tipico = Mediana(porMes.Select(m => m.Importe));
            if (tipico < ImporteMinimo)
            {
                continue;
            }

            var parecidos = porMes.Where(m => Math.Abs(m.Importe - tipico) <= tipico * Tolerancia).OrderBy(m => m.Mes).ToList();
            if (parecidos.Count < MesesMinimos)
            {
                continue;
            }

            var concepto = g.GroupBy(f => f.Concepto).OrderByDescending(c => c.Sum(f => f.Importe)).First().Key;
            var nombre = g.Select(f => f.EmisorNombre).FirstOrDefault(n => n.Length > 0) ?? g.Key;
            res.Add(new Recurrente(g.Key, nombre, parecidos.Count, Math.Round(tipico, 2), Math.Round(porMes.Sum(m => m.Importe), 2),
                $"{parecidos[0].Mes.Year:D4}-{parecidos[0].Mes.Month:D2}", $"{parecidos[^1].Mes.Year:D4}-{parecidos[^1].Mes.Month:D2}", concepto));
        }

        return res.OrderByDescending(r => r.ImporteTipico * r.Meses).ToList();
    }

    private static decimal Mediana(IEnumerable<decimal> valores)
    {
        var v = valores.OrderBy(x => x).ToList();
        return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2;
    }
}
