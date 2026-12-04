using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AuxiliarContable.IA;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// El modelo dice que una herramienta «no respondió» o que «no pudo consultar la ley» sin haber pedido ninguna en el
/// turno (pasó el 3-dic-2026 con el gateway: contestó de memoria y culpó a la búsqueda). Antes de enseñar esa respuesta
/// se le avisa una vez que las herramientas sí están y que las pida.
/// </summary>
public static class FalloSinHerramientas
{
    private static readonly Regex Dice = new(
        @"no\s+pude\s+(consultar|revisar|leer|buscar|usar|acceder)|(herramientas?|b[uú]squeda|consulta|buscador)[^.\n]{0,40}no\s+(respond|funcion|est[aá]n?\s+disponible|carg)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, System.TimeSpan.FromMilliseconds(200));

    public static bool Es(string? texto, IEnumerable<BloqueDeUsoDeHerramienta> usosDelTurno) =>
        !string.IsNullOrWhiteSpace(texto) && !usosDelTurno.Any() && Dice.IsMatch(texto);

    public const string Aviso =
        "AVISO DEL SISTEMA (no lo ve la persona): en este turno NO pediste ninguna herramienta, así que ninguna falló. Tus " +
        "herramientas sí están disponibles. Si la pregunta toca leyes, reglas o criterios, pide consultar_leyes (y las que " +
        "necesites) en «herramientas» y contesta con lo que devuelvan. No digas que una herramienta no respondió si no la pediste. " +
        "La persona NO vio tu borrador anterior: contesta como si fuera tu primera respuesta, sin «ya pude revisar», «como te " +
        "dije» ni «lo que cambia de lo anterior».";
}
