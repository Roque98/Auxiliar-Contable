using System.Text.RegularExpressions;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// El modelo deja escrito que algo no lo revisó, teniendo con qué revisarlo (5-dic-2026, piñatas en una dulcería:
/// «No revisé el IEPS a alimentos de alta densidad calórica… confírmalo» y «el artículo me llegó cortado»). Antes de
/// enseñar esa respuesta se le avisa una vez que lo consulte ahora.
/// </summary>
public static class PendienteSinConsultar
{
    private static readonly Regex Dice = new(
        @"\bno\s+(lo\s+|la\s+|los\s+|las\s+)?(revis[eé]|verifiqu[eé]|consult[eé]|alcanc[eé]\s+a\s+(ver|leer|revisar))\b|\blleg[oó]\s+(cortad|incomplet|recortad)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, System.TimeSpan.FromMilliseconds(200));

    public static bool Es(string? texto) => !string.IsNullOrWhiteSpace(texto) && Dice.IsMatch(texto);

    public const string Aviso =
        "AVISO DEL SISTEMA (no lo ve la persona): tu borrador dice que algo no lo revisaste o que un artículo te llegó cortado. " +
        "Tienes las herramientas: revísalo ahora. Si es otro impuesto o ley (p. ej. el IEPS, ley «LIEPS»), pide consultar_leyes " +
        "con esa ley; si un artículo llegó cortado, lee su «parteQueCoincide» o busca de nuevo con las palabras de la parte que " +
        "te faltó. Contesta con lo que encuentres, como si fuera tu primera respuesta, sin «no revisé», «me llegó cortado» ni " +
        "«ya pude revisar». Si de verdad no hay con qué confirmarlo, dilo como siguiente paso concreto, no como duda.";
}
