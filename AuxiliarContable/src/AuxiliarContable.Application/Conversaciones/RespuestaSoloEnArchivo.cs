using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.IA;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// El modelo armó el archivo y en el chat solo dijo «Listo, respuesta entregada arriba» (4-dic-2026, nómina de 5
/// trabajadores): creyó que lo que escribió dentro del Excel ya lo veía la persona. Antes de enseñar esa línea se le
/// avisa una vez que escriba la respuesta en el chat.
/// </summary>
public static class RespuestaSoloEnArchivo
{
    /// <summary>Menos que esto no es una respuesta, es un «listo».</summary>
    public const int MinimoVisible = 300;

    public static bool Es(string? texto, IEnumerable<string> visiblesDelTurno, IEnumerable<BloqueDeUsoDeHerramienta> usosDelTurno) =>
        usosDelTurno.Any(u => u.Nombre == HerramientasDelAsistente.GenerarArchivo)
        && (texto ?? string.Empty).Trim().Length + visiblesDelTurno.Sum(v => v.Trim().Length) < MinimoVisible;

    public const string Aviso =
        "AVISO DEL SISTEMA (no lo ve la persona): la persona NO ve lo que escribiste dentro del archivo ni lo que devolvieron " +
        "las herramientas; solo ve lo que escribes en el chat, y el botón del archivo sale abajo de tu respuesta. Escribe " +
        "ahora la respuesta completa en el chat (con su desglose, sus cifras y lo que pidió), como si fuera la primera vez, " +
        "sin «listo», «arriba» ni «ya te lo entregué». No vuelvas a armar el archivo.";
}
