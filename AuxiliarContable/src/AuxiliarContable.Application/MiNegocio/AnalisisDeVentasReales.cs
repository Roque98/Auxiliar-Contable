using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Las ventas sin inflación (sin IA): cada mes se lleva a pesos del último INPC publicado y se comparan los últimos doce
/// meses contra los doce anteriores. Vender 10 % más con 5 % de inflación es crecer 5 %; vender igual es caer. Sirve para
/// ver el «techo» del negocio: ventas reales planas o a la baja varios meses.
/// </summary>
public static class AnalisisDeVentasReales
{
    /// <summary>Por arriba de +3 % real es crecer; por abajo de −3 %, caer; en medio, estancado (método, a calibrar).</summary>
    public const decimal Banda = 3m;

    /// <summary>Meses con ventas que necesita cada periodo de doce para comparar.</summary>
    public const int MesesMinimos = 9;

    public const string Creciendo = "creciendo";
    public const string Estancado = "estancado";
    public const string Cayendo = "cayendo";

    public sealed record Mes(int Clave, decimal Nominal, decimal Real);

    public sealed record Resultado(string Estado, decimal UltimosDoceNominal, decimal AnterioresDoceNominal, decimal CrecimientoNominal,
        decimal UltimosDoceReal, decimal AnterioresDoceReal, decimal CrecimientoReal, decimal Inflacion, int MesDelIndice, List<Mes> Meses);

    /// <param name="ventas">Ventas sin IVA por mes (clave AAAAMM).</param>
    /// <param name="inpc">INPC por mes (clave AAAAMM).</param>
    /// <param name="hasta">El último mes (clave AAAAMM) del análisis.</param>
    public static Resultado? Calcular(IReadOnlyDictionary<int, decimal> ventas, IReadOnlyDictionary<int, decimal> inpc, int hasta)
    {
        var conIndice = inpc.Where(kv => kv.Key <= hasta && kv.Value > 0).OrderBy(kv => kv.Key).ToList();
        if (conIndice.Count == 0)
        {
            return null;
        }

        var (mesDelIndice, base_) = (conIndice[^1].Key, conIndice[^1].Value);
        decimal Indice(int clave) => inpc.TryGetValue(clave, out var v) && v > 0 ? v : base_; // el mes sin INPC publicado aún: el último
        var meses = Enumerable.Range(0, 24).Select(i => Clave(hasta, -i)).Reverse()
            .Select(c => new Mes(c, Math.Round(ventas.GetValueOrDefault(c), 2), Math.Round(ventas.GetValueOrDefault(c) * base_ / Indice(c), 2)))
            .ToList();
        var anteriores = meses.Take(12).ToList();
        var ultimos = meses.Skip(12).ToList();
        if (anteriores.Count(m => m.Nominal > 0) < MesesMinimos || ultimos.Count(m => m.Nominal > 0) < MesesMinimos)
        {
            return null;
        }

        decimal Pct(decimal a, decimal b) => b == 0 ? 0 : Math.Round((a / b - 1) * 100, 1);
        var (un, an) = (ultimos.Sum(m => m.Nominal), anteriores.Sum(m => m.Nominal));
        var (ur, ar) = (ultimos.Sum(m => m.Real), anteriores.Sum(m => m.Real));
        var real = Pct(ur, ar);
        var inflacion = Pct(ultimos.Average(m => Indice(m.Clave)), anteriores.Average(m => Indice(m.Clave)));
        var estado = real > Banda ? Creciendo : real < -Banda ? Cayendo : Estancado;
        return new Resultado(estado, Math.Round(un, 2), Math.Round(an, 2), Pct(un, an), Math.Round(ur, 2), Math.Round(ar, 2), real, inflacion, mesDelIndice, meses);
    }

    public static int Clave(int clave, int meses)
    {
        var f = new DateOnly(clave / 100, clave % 100, 1).AddMonths(meses);
        return f.Year * 100 + f.Month;
    }
}
