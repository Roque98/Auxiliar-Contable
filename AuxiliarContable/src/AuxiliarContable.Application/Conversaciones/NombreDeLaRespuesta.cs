using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AuxiliarContable.IA;
using Volo.Abp;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// El nombre del Excel o PDF de una respuesta tiene que decir de qué es (pedido 30-nov-2026: todos se bajaban como
/// «Respuesta del asistente (3).xlsx»). Si en el turno se armó el Excel del cálculo, su nombre (lo pone el modelo con los
/// datos clave); si no, la pregunta que lo originó.
/// </summary>
public static class NombreDeLaRespuesta
{
    private static readonly Regex Relleno = new(
        @"^((oye|hola|buen[oa]s?( d[ií]as| tardes| noches)?|por ?favor|porfa|quiero que( me)?|quisiera( que)?|necesito( que)?|" +
        @"me (puedes|podr[ií]as)|puedes|podr[ií]as|ay[uú]dame a)[,\s]+)+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Un título corto con la pregunta: su primera oración, sin saludos ni «me puedes…», hasta 70 caracteres.</summary>
    public static string? DeLaPregunta(string? pregunta)
    {
        if (string.IsNullOrWhiteSpace(pregunta))
        {
            return null;
        }

        var t = pregunta.Trim().Split('\n')[0];
        t = Regex.Replace(t, "[¿?¡!\"«»*_#`|/\\:<>]", " ");
        var corte = Regex.Match(t, @"[.;](\s|$)");
        if (corte.Success && corte.Index > 15)
        {
            t = t[..corte.Index];
        }

        t = Regex.Replace(t, @"\s+", " ").Trim();
        t = Relleno.Replace(t, "");
        if (t.Length > 70)
        {
            t = t[..70];
            var espacio = t.LastIndexOf(' ');
            if (espacio > 30)
            {
                t = t[..espacio];
            }
        }

        t = t.Trim(' ', ',', '.', '-');
        return t.Length < 3 ? null : char.ToUpperInvariant(t[0]) + t[1..];
    }

    /// <summary>El nombre de cada respuesta del asistente, por turno (de la pregunta a la siguiente).</summary>
    public static Dictionary<System.Guid, string> DeLasRespuestas(IEnumerable<MensajeDeConversacion> mensajes)
    {
        var nombres = new Dictionary<System.Guid, string>();
        string? pregunta = null;
        var turno = new List<MensajeDeConversacion>();

        void Cerrar()
        {
            var respuestas = turno.Where(m => m.Rol == RolDelMensaje.Asistente).ToList();
            var excel = respuestas.SelectMany(m => m.ATurno().Bloques.OfType<BloqueDeUsoDeHerramienta>())
                .LastOrDefault(ExcelDelCalculo.EsExcelConCalculo);
            string? nombre = null;
            if (excel is not null)
            {
                try
                {
                    nombre = HerramientasDelAsistente.ArchivoPedido(excel.Entrada).Nombre;
                }
                catch (UserFriendlyException)
                {
                    // Mal formado: se queda con la pregunta.
                }
            }

            nombre = string.IsNullOrWhiteSpace(nombre) ? DeLaPregunta(pregunta) : nombre.Trim();
            if (nombre is not null)
            {
                foreach (var r in respuestas)
                {
                    nombres[r.Id] = nombre;
                }
            }

            turno.Clear();
        }

        foreach (var m in mensajes.OrderBy(m => m.Numero))
        {
            if (m.Rol == RolDelMensaje.Usuario)
            {
                Cerrar();
                pregunta = m.Texto;
            }
            else
            {
                turno.Add(m);
            }
        }

        Cerrar();
        return nombres;
    }
}
