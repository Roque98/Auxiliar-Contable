using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Qué tanto depende el negocio de pocos clientes o pocos proveedores, sin IA:
/// - Índice Herfindahl-Hirschman (HHI) = suma de las participaciones al cuadrado, en puntos de 0 a 10,000.
///   Escala de lectura (elección de método, tomada de la que usa la autoridad de competencia para mercados; aquí solo
///   sirve de referencia): hasta 1,500 baja, hasta 2,500 moderada, más de 2,500 alta.
/// - «Equivale a»: 10,000 / HHI, cuántos clientes (o proveedores) del mismo tamaño darían la misma dependencia.
/// - Pareto ABC: ordenados de mayor a menor, A son los que juntan el primer 80 % del importe (incluido el que lo
///   cruza), B hasta el 95 % y C el resto.
/// El público en general (XAXX010101000) no es un cliente sino muchos: se deja fuera del índice y se informa aparte.
/// </summary>
public static class AnalisisDeConcentracion
{
    public const decimal HastaBaja = 1500m;
    public const decimal HastaModerada = 2500m;
    public const decimal PrincipalQueAlerta = 30m;

    public sealed record Resultado(decimal Hhi, string Nivel, decimal Equivale, decimal Principal, decimal Cinco, int Cuantos,
        Dictionary<string, string> Clases);

    public static Resultado? Calcular(IEnumerable<(string Clave, decimal Importe)> partes)
    {
        var lista = partes.Where(p => p.Importe > 0).OrderByDescending(p => p.Importe).ToList();
        var total = lista.Sum(p => p.Importe);
        if (lista.Count == 0 || total <= 0)
        {
            return null;
        }

        var porcentajes = lista.Select(p => p.Importe / total * 100).ToList();
        var hhi = porcentajes.Sum(x => x * x);
        var clases = new Dictionary<string, string>();
        decimal acumulado = 0;
        for (var i = 0; i < lista.Count; i++)
        {
            var antes = acumulado;
            acumulado += porcentajes[i];
            clases[lista[i].Clave] = antes < 80 ? "A" : antes < 95 ? "B" : "C";
        }

        return new Resultado(Math.Round(hhi, 0), Nivel(hhi), Math.Round(10000 / hhi, 1), Math.Round(porcentajes[0], 1),
            Math.Round(porcentajes.Take(5).Sum(), 1), lista.Count, clases);
    }

    public static string Nivel(decimal hhi) => hhi <= HastaBaja ? "baja" : hhi <= HastaModerada ? "moderada" : "alta";
}
