using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El inventario del negocio, de sus pólizas y de los conceptos de sus CFDI, sin IA:
/// - Saldo de inventarios (115) al cierre, por subcuenta, menos la estimación de obsoletos (116).
/// - Por mes: lo que entró al inventario (cargos a 115), lo que salió (abonos), el saldo al cierre, el costo de ventas
///   (501-504) y las ventas (401-402).
/// - Rotación = costo de ventas de los últimos doce meses / inventario promedio de esos meses (los meses con información);
///   días de inventario = 365 / rotación. Si hay menos de doce meses, el costo se lleva a un año.
/// - Por producto (CFDI de los últimos doce meses): lo que compra y lo que vende con la misma clave SAT y unidad, su costo y
///   precio promedio, el margen, las unidades que quedarían y cuánto lleva sin venderse.
/// </summary>
public static class AnalisisDeInventarios
{
    /// <summary>Días sin venderse a partir de los cuales un producto con existencias es de lento movimiento.</summary>
    public const int DiasDeLentoMovimiento = 90;

    public sealed record Mes(int Clave, decimal Entradas, decimal Salidas, decimal Saldo, decimal CostoDeVentas, decimal Ventas);

    public sealed class Calculo
    {
        public decimal Saldo { get; set; }

        /// <summary>Estimación de inventarios obsoletos y de lento movimiento (116), en positivo.</summary>
        public decimal Estimacion { get; set; }

        public Dictionary<string, decimal> PorCuenta { get; } = new(StringComparer.Ordinal);
        public List<Mes> PorMes { get; } = [];
        public decimal CostoDeVentasDelAnio { get; set; }
        public decimal VentasDelAnio { get; set; }
        public bool HayMovimientos { get; set; }
        public decimal InventarioPromedio { get; set; }
        public decimal? Rotacion { get; set; }
        public int? DiasDeInventario { get; set; }

        /// <summary>Utilidad bruta / ventas del año, en %; null sin ventas.</summary>
        public decimal? MargenBruto => VentasDelAnio == 0 ? null : Math.Round((VentasDelAnio - CostoDeVentasDelAnio) / VentasDelAnio * 100, 1);
    }

    public static bool EsInventario(string cuenta) => cuenta.StartsWith("115", StringComparison.Ordinal);

    public static bool EsCostoDeVentas(string cuenta) => cuenta.Length >= 3 && cuenta[..3] is "501" or "502" or "503" or "504";

    private static bool EsVenta(string cuenta) => cuenta.Length >= 3 && cuenta[..3] is "401" or "402";

    /// <param name="apertura">Saldo deudor de apertura de cada cuenta (115 y 116).</param>
    /// <param name="primeraClave">El primer mes (AAAAMM) con información: apertura o primera póliza.</param>
    public static Calculo Calcular(IEnumerable<AnalisisDeProveedores.PolizaDelLibro> polizas, IReadOnlyDictionary<string, decimal> apertura,
        int? primeraClave, int anio, int mes)
    {
        var c = new Calculo();
        var corte = anio * 100 + mes;
        var desde = anio * 100 + 1;
        foreach (var (cuenta, inicial) in apertura.Where(a => EsInventario(a.Key)))
        {
            c.PorCuenta[cuenta] = c.PorCuenta.GetValueOrDefault(cuenta) + inicial;
        }

        c.Estimacion = -apertura.Where(a => a.Key.StartsWith("116", StringComparison.Ordinal)).Sum(a => a.Value);
        var porMes = new SortedDictionary<int, (decimal Entradas, decimal Salidas, decimal Costo, decimal Ventas)>();
        foreach (var p in polizas.Where(p => p.Clave <= corte))
        {
            var x = porMes.GetValueOrDefault(p.Clave);
            foreach (var m in p.Poliza.Movimientos)
            {
                if (EsInventario(m.Cuenta))
                {
                    c.PorCuenta[m.Cuenta] = c.PorCuenta.GetValueOrDefault(m.Cuenta) + m.Debe - m.Haber;
                    x.Entradas += m.Debe;
                    x.Salidas += m.Haber;
                    c.HayMovimientos = true;
                }
                else if (m.Cuenta.StartsWith("116", StringComparison.Ordinal))
                {
                    c.Estimacion += m.Haber - m.Debe;
                }
                else if (EsCostoDeVentas(m.Cuenta))
                {
                    x.Costo += m.Debe - m.Haber;
                }
                else if (EsVenta(m.Cuenta))
                {
                    x.Ventas += m.Haber - m.Debe;
                }
            }

            porMes[p.Clave] = x;
        }

        c.Saldo = Math.Round(c.PorCuenta.Values.Sum(), 2);
        c.Estimacion = Math.Round(c.Estimacion, 2);
        foreach (var k in c.PorCuenta.Keys.ToList())
        {
            c.PorCuenta[k] = Math.Round(c.PorCuenta[k], 2);
        }

        c.CostoDeVentasDelAnio = Math.Round(porMes.Where(kv => kv.Key >= desde).Sum(kv => kv.Value.Costo), 2);
        c.VentasDelAnio = Math.Round(porMes.Where(kv => kv.Key >= desde).Sum(kv => kv.Value.Ventas), 2);

        // Los doce meses al cierre, todos (aunque no tengan pólizas), con el saldo al cierre de cada uno
        var saldo = apertura.Where(a => EsInventario(a.Key)).Sum(a => a.Value) + porMes.Where(kv => kv.Key <= Clave(anio, mes, -12))
            .Sum(kv => kv.Value.Entradas - kv.Value.Salidas);
        for (var i = 11; i >= 0; i--)
        {
            var clave = Clave(anio, mes, -i);
            var x = porMes.GetValueOrDefault(clave);
            saldo += x.Entradas - x.Salidas;
            if (primeraClave is { } pc && clave >= pc)
            {
                c.PorMes.Add(new Mes(clave, Math.Round(x.Entradas, 2), Math.Round(x.Salidas, 2), Math.Round(saldo, 2), Math.Round(x.Costo, 2), Math.Round(x.Ventas, 2)));
            }
        }

        if (c.PorMes.Count > 0)
        {
            c.InventarioPromedio = Math.Round(c.PorMes.Average(m => m.Saldo), 2);
            var costoAnual = c.PorMes.Sum(m => m.CostoDeVentas) / c.PorMes.Count * 12;
            if (c.InventarioPromedio > 0 && costoAnual > 0)
            {
                c.Rotacion = Math.Round(costoAnual / c.InventarioPromedio, 2);
                c.DiasDeInventario = (int)Math.Round(365 / (costoAnual / c.InventarioPromedio));
            }
        }

        return c;
    }

    private static int Clave(int anio, int mes, int meses)
    {
        var f = new DateOnly(anio, mes, 1).AddMonths(meses);
        return f.Year * 100 + f.Month;
    }

    /// <summary>Días ponderados por importe de una lista (días de cobro o de pago de todos los clientes o proveedores).</summary>
    public static int? Ponderado(IEnumerable<(int Dias, decimal Importe)> piezas)
    {
        var l = piezas.ToList();
        var total = l.Sum(x => x.Importe);
        return total <= 0 ? null : (int)Math.Round(l.Sum(x => x.Dias * x.Importe) / total);
    }

    public sealed record Producto(string Clave, string ClaveUnidad, string Unidad, string Descripcion, decimal Comprado, decimal CostoPromedio,
        decimal Vendido, decimal PrecioPromedio, decimal? Margen, decimal Existencia, DateOnly UltimaCompra, DateOnly? UltimaVenta,
        int DiasSinVender, bool LentoMovimiento, decimal ValorDeExistencia);

    /// <summary>
    /// Los productos que compra y también vende (misma llave de <see cref="AnalisisDePrecios.Llave"/>). Lo que solo se compra
    /// (gastos, insumos que se transforman) no entra: no hay con qué compararlo. La existencia es una estimación: lo
    /// comprado menos lo vendido en el periodo, sin el inventario inicial.
    /// </summary>
    public static List<Producto> Productos(IReadOnlyList<AnalisisDePrecios.Linea> compras, IReadOnlyList<AnalisisDePrecios.Linea> ventas, DateOnly corte)
    {
        static string L(AnalisisDePrecios.Linea l) => AnalisisDePrecios.Llave(l.Clave, l.ClaveUnidad, l.Descripcion);
        var vendidos = ventas.Where(l => l.Cantidad > 0).GroupBy(L).ToDictionary(g => g.Key, g => g.ToList());
        var productos = new List<Producto>();
        foreach (var g in compras.Where(l => l.Cantidad > 0).GroupBy(L))
        {
            if (!vendidos.TryGetValue(g.Key, out var v))
            {
                continue;
            }

            var comprado = g.Sum(l => l.Cantidad);
            var costo = g.Sum(l => l.Cantidad * l.Precio) / comprado;
            var vendido = v.Sum(l => l.Cantidad);
            var precio = v.Sum(l => l.Cantidad * l.Precio) / vendido;
            var existencia = comprado - vendido;
            var ultimaCompra = g.Max(l => l.Fecha);
            var ultimaVenta = v.Max(l => l.Fecha);
            var dias = corte.DayNumber - ultimaVenta.DayNumber;
            var primera = g.OrderBy(l => l.Fecha).First();
            productos.Add(new Producto(primera.Clave, primera.ClaveUnidad, primera.Unidad,
                g.GroupBy(l => l.Descripcion).OrderByDescending(d => d.Count()).First().Key,
                Math.Round(comprado, 4), Math.Round(costo, 4), Math.Round(vendido, 4), Math.Round(precio, 4),
                precio == 0 ? null : Math.Round((precio - costo) / precio * 100, 1), Math.Round(existencia, 4), ultimaCompra, ultimaVenta,
                Math.Max(0, dias), existencia > 0 && dias > DiasDeLentoMovimiento, Math.Round(Math.Max(0, existencia) * costo, 2)));
        }

        return productos.OrderByDescending(p => p.LentoMovimiento).ThenByDescending(p => p.ValorDeExistencia).ThenByDescending(p => p.Vendido * p.PrecioPromedio).ToList();
    }
}
