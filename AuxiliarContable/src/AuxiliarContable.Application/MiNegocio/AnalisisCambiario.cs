using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Qué parte de lo que compra y vende el negocio está en otra moneda, de los CFDI de ingreso de los últimos doce meses
/// (sin IA). Cada concepto trae su moneda y su tipo de cambio: el importe en pesos es (importe − descuento) × tipo de cambio.
/// - Por moneda: compras y ventas en la moneda original, en pesos y el tipo de cambio promedio ponderado.
/// - Posición: ventas − compras en la moneda original. Si compra más de lo que vende en dólares, una subida del dólar
///   le encarece el costo sin subirle el ingreso; si vende más de lo que compra, le favorece. «Sensibilidad»: cuánto
///   cambiaría su margen en pesos con un 10 % de movimiento del tipo de cambio.
/// </summary>
public static class AnalisisCambiario
{
    public const string Pesos = "MXN";
    public const decimal Movimiento = 0.10m;

    public sealed record Renglon(bool Venta, string Moneda, decimal ImporteOriginal, decimal TipoDeCambio);

    public sealed record PorMoneda(string Moneda, decimal ComprasOriginal, decimal VentasOriginal, decimal ComprasPesos, decimal VentasPesos,
        decimal TipoDeCambioPromedio, decimal Posicion, decimal Sensibilidad);

    public sealed record Resultado(decimal ComprasPesos, decimal VentasPesos, decimal PorcentajeDeCompras, decimal PorcentajeDeVentas, List<PorMoneda> Monedas);

    public static Resultado? Calcular(IEnumerable<Renglon> renglones)
    {
        var lista = renglones.Where(r => r.ImporteOriginal > 0).Select(r => r with
        {
            Moneda = string.IsNullOrWhiteSpace(r.Moneda) ? Pesos : r.Moneda.Trim().ToUpperInvariant(),
            TipoDeCambio = r.TipoDeCambio > 0 ? r.TipoDeCambio : 1,
        }).ToList();
        var compras = lista.Where(r => !r.Venta).Sum(r => r.ImporteOriginal * r.TipoDeCambio);
        var ventas = lista.Where(r => r.Venta).Sum(r => r.ImporteOriginal * r.TipoDeCambio);
        var extranjeras = lista.Where(r => r.Moneda is not (Pesos or "XXX")).GroupBy(r => r.Moneda).Select(g =>
        {
            var co = g.Where(r => !r.Venta).Sum(r => r.ImporteOriginal);
            var vo = g.Where(r => r.Venta).Sum(r => r.ImporteOriginal);
            var cp = g.Where(r => !r.Venta).Sum(r => r.ImporteOriginal * r.TipoDeCambio);
            var vp = g.Where(r => r.Venta).Sum(r => r.ImporteOriginal * r.TipoDeCambio);
            var tc = (cp + vp) / (co + vo);
            var posicion = vo - co;
            return new PorMoneda(g.Key, R(co), R(vo), R(cp), R(vp), Math.Round(tc, 4), R(posicion), R(posicion * tc * Movimiento));
        }).OrderByDescending(m => m.ComprasPesos + m.VentasPesos).ToList();
        if (extranjeras.Count == 0)
        {
            return null;
        }

        return new Resultado(R(compras), R(ventas),
            compras == 0 ? 0 : Math.Round(extranjeras.Sum(m => m.ComprasPesos) / compras * 100, 1),
            ventas == 0 ? 0 : Math.Round(extranjeras.Sum(m => m.VentasPesos) / ventas * 100, 1), extranjeras);
    }

    private static decimal R(decimal x) => Math.Round(x, 2);
}
