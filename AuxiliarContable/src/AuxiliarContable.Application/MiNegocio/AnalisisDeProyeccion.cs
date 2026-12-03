using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El dinero de las próximas 13 semanas (sin IA): parte del saldo de caja y bancos y repite el ritmo de entradas y salidas de
/// los últimos tres meses. Junto va un escenario de presión: que el cliente principal compre la mitad. No predice ventas;
/// avisa con tiempo la semana en que, a este ritmo, el dinero no alcanzaría.
/// </summary>
public static class AnalisisDeProyeccion
{
    public const int Semanas = 13;

    /// <summary>En el escenario de presión, qué parte de lo que compra el cliente principal deja de entrar.</summary>
    public const decimal CaidaDelPrincipal = 0.5m;

    public sealed record Mes(int Anio, int Mes_, decimal Entradas, decimal Salidas);

    public sealed record Semana(DateOnly Inicio, decimal Normal, decimal Presion);

    public sealed record Resultado(decimal EntradaSemanal, decimal SalidaSemanal, decimal EntradaSemanalPresion, List<Semana> Semanas,
        DateOnly? EnRojoNormal, DateOnly? EnRojoPresion, decimal Minimo, decimal MinimoPresion);

    /// <param name="saldo">Caja más bancos al cierre.</param>
    /// <param name="meses">Los meses recientes con movimiento (se usan los tres últimos).</param>
    /// <param name="principal">Parte de las ventas que es del cliente principal (0 a 1; sin el público en general).</param>
    /// <param name="desde">El primer día de la proyección (el siguiente al cierre).</param>
    public static Resultado? Calcular(decimal saldo, IEnumerable<Mes> meses, decimal principal, DateOnly desde)
    {
        var tres = meses.Where(m => m.Entradas != 0 || m.Salidas != 0).OrderBy(m => m.Anio * 100 + m.Mes_).TakeLast(3).ToList();
        if (tres.Count == 0)
        {
            return null;
        }

        var dias = tres.Sum(m => DateTime.DaysInMonth(m.Anio, m.Mes_));
        var entrada = tres.Sum(m => m.Entradas) / dias * 7;
        var salida = tres.Sum(m => m.Salidas) / dias * 7;
        var entradaPresion = entrada * (1 - Math.Clamp(principal, 0, 1) * CaidaDelPrincipal);
        var semanas = Enumerable.Range(1, Semanas).Select(k => new Semana(desde.AddDays(7 * (k - 1)),
            Math.Round(saldo + k * (entrada - salida), 2), Math.Round(saldo + k * (entradaPresion - salida), 2))).ToList();
        return new Resultado(Math.Round(entrada, 2), Math.Round(salida, 2), Math.Round(entradaPresion, 2), semanas,
            semanas.FirstOrDefault(s => s.Normal < 0)?.Inicio, semanas.FirstOrDefault(s => s.Presion < 0)?.Inicio,
            Math.Min(saldo, semanas.Min(s => s.Normal)), Math.Min(saldo, semanas.Min(s => s.Presion)));
    }

    /// <summary>Pago mensual fijo de un crédito (amortización con pagos iguales).</summary>
    public static decimal PagoMensual(decimal monto, decimal tasaAnual, int meses)
    {
        if (meses <= 0)
        {
            return 0;
        }

        var i = (double)tasaAnual / 100 / 12;
        return i == 0 ? monto / meses : Math.Round(monto * (decimal)(i / (1 - Math.Pow(1 + i, -meses))), 2);
    }

    /// <summary>El monto que se puede pedir si el pago mensual no debe pasar de <paramref name="pago"/>.</summary>
    public static decimal MontoMaximo(decimal pago, decimal tasaAnual, int meses)
    {
        if (meses <= 0 || pago <= 0)
        {
            return 0;
        }

        var i = (double)tasaAnual / 100 / 12;
        return i == 0 ? pago * meses : Math.Round(pago * (decimal)((1 - Math.Pow(1 + i, -meses)) / i), 2);
    }
}
