using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El precio de cada producto que compra el cliente (de los conceptos de sus CFDI recibidos), sin IA:
/// - Producto = clave SAT + unidad (con la clave genérica 01010101, también la descripción).
/// - Precio = (importe − descuento) / cantidad, en pesos. Promedio ponderado por cantidad.
/// - Por proveedor: su precio promedio y el último; el mejor precio entre proveedores y lo que se habría ahorrado
///   comprando todo a ese precio.
/// - Referencia anónima: el precio que pagan OTROS clientes del despacho, solo si son al menos
///   <see cref="MinimoDeClientes"/> distintos y ninguno compró más de <see cref="PesoMaximoDeUnCliente"/> del importe del
///   grupo (que la cifra no retrate a uno solo); se da la mediana y el rango medio (25 %-75 %) de sus promedios, nunca
///   quién ni a quién le compra. Regla del dueño del despacho (2-dic-2026): se cruza, pero nunca se revela ni se deja
///   deducir quién es el otro cliente.
/// </summary>
public static class AnalisisDePrecios
{
    public const int MinimoDeClientes = 5;
    public const decimal PesoMaximoDeUnCliente = 0.5m;
    public const string ClaveGenerica = "01010101";

    public sealed record Linea(Guid Organizacion, string EmisorRfc, string EmisorNombre, DateOnly Fecha, string Clave, string ClaveUnidad,
        string Unidad, string Descripcion, decimal Cantidad, decimal Precio);

    public sealed record PrecioDeProveedor(string Rfc, string Nombre, decimal Cantidad, decimal Total, decimal Promedio, decimal Ultimo, DateOnly UltimaFecha);

    public sealed record Referencia(int Clientes, decimal Mediana, decimal P25, decimal P75);

    public sealed record Producto(string Llave, string Clave, string ClaveUnidad, string Unidad, string Descripcion, decimal Cantidad, decimal Total,
        decimal Promedio, decimal Minimo, decimal Maximo, decimal Primero, decimal Ultimo, DateOnly PrimeraFecha, DateOnly UltimaFecha,
        List<PrecioDeProveedor> Proveedores, decimal AhorroPosible, Referencia? Referencia);

    public static string Llave(string clave, string claveUnidad, string descripcion) =>
        clave == ClaveGenerica || clave.Length == 0 ? $"{clave}|{claveUnidad}|{Normaliza(descripcion)}" : $"{clave}|{claveUnidad}";

    /// <summary>Minúsculas, sin acentos ni signos y con los espacios juntos: «Tornillo 1/2"» = «TORNILLO 1 2».</summary>
    public static string Normaliza(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>
    /// <paramref name="propias"/>: las compras del cliente. <paramref name="deOtros"/>: compras de otros clientes con las
    /// mismas llaves (pueden venir de cualquier producto; se filtran aquí).
    /// </summary>
    public static List<Producto> Calcular(IReadOnlyList<Linea> propias, IReadOnlyList<Linea> deOtros)
    {
        var referencias = deOtros.Where(l => l.Cantidad > 0 && l.Precio > 0)
            .GroupBy(l => Llave(l.Clave, l.ClaveUnidad, l.Descripcion))
            .ToDictionary(g => g.Key, g => Referenciar(g));

        var productos = new List<Producto>();
        foreach (var g in propias.Where(l => l.Cantidad > 0 && l.Precio > 0).GroupBy(l => Llave(l.Clave, l.ClaveUnidad, l.Descripcion)))
        {
            var lineas = g.OrderBy(l => l.Fecha).ToList();
            var cantidad = lineas.Sum(l => l.Cantidad);
            var total = lineas.Sum(l => l.Cantidad * l.Precio);
            var proveedores = lineas.GroupBy(l => l.EmisorRfc).Select(p =>
            {
                var q = p.Sum(l => l.Cantidad);
                var t = p.Sum(l => l.Cantidad * l.Precio);
                var ultima = p.MaxBy(l => l.Fecha)!;
                return new PrecioDeProveedor(p.Key, p.Select(l => l.EmisorNombre).FirstOrDefault(n => n.Length > 0) ?? p.Key, R(q, 4), R(t), R(t / q, 4),
                    R(ultima.Precio, 4), ultima.Fecha);
            }).OrderBy(p => p.Promedio).ToList();
            var mejor = proveedores[0].Promedio;
            var ahorro = proveedores.Sum(p => Math.Max(0, p.Promedio - mejor) * p.Cantidad);
            var descripcion = lineas.GroupBy(l => l.Descripcion).OrderByDescending(d => d.Count()).First().Key;
            productos.Add(new Producto(g.Key, lineas[0].Clave, lineas[0].ClaveUnidad, lineas[0].Unidad, descripcion, R(cantidad, 4), R(total),
                R(total / cantidad, 4), R(lineas.Min(l => l.Precio), 4), R(lineas.Max(l => l.Precio), 4), R(lineas[0].Precio, 4), R(lineas[^1].Precio, 4),
                lineas[0].Fecha, lineas[^1].Fecha, proveedores, R(ahorro), referencias.GetValueOrDefault(g.Key)));
        }

        return productos.OrderByDescending(p => p.Total).ToList();
    }

    /// <summary>Un promedio por cliente (que ninguno pese más por comprar más), y de esos promedios la mediana y el rango medio.</summary>
    private static Referencia? Referenciar(IEnumerable<Linea> lineas)
    {
        var grupos = lineas.GroupBy(l => l.Organizacion)
            .Select(c => (Importe: c.Sum(l => l.Cantidad * l.Precio), Cantidad: c.Sum(l => l.Cantidad))).ToList();
        var total = grupos.Sum(c => c.Importe);
        var porCliente = grupos.Select(c => c.Importe / c.Cantidad).OrderBy(x => x).ToList();
        return porCliente.Count < MinimoDeClientes || total <= 0 || grupos.Any(c => c.Importe / total > PesoMaximoDeUnCliente)
            ? null
            : new Referencia(porCliente.Count, R(Percentil(porCliente, 0.5m), 4), R(Percentil(porCliente, 0.25m), 4), R(Percentil(porCliente, 0.75m), 4));
    }

    private static decimal Percentil(List<decimal> ordenados, decimal p)
    {
        var pos = (ordenados.Count - 1) * p;
        var i = (int)Math.Floor(pos);
        return i + 1 < ordenados.Count ? ordenados[i] + (ordenados[i + 1] - ordenados[i]) * (pos - i) : ordenados[i];
    }

    private static decimal R(decimal x, int decimales = 2) => Math.Round(x, decimales);
}
