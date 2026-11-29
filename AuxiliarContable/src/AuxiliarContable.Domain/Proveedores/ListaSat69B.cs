using System;
using System.Collections.Generic;
using System.Collections.Frozen;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Volo.Abp.DependencyInjection;

namespace AuxiliarContable.Proveedores;

/// <summary>
/// La lista del artículo 69-B del CFF (contribuyentes que facturan operaciones presuntamente inexistentes) que publica el
/// SAT como CSV público (Listado_Completo_69-B.csv). Se baja en el servidor (ListaSat69BWorker) y se consulta aquí, en
/// memoria: el RFC del proveedor no sale a ningún lado. Si todavía no se ha bajado, <see cref="Disponible"/> es false
/// y nadie debe decir «no está en la lista».
/// </summary>
public class ListaSat69B : ISingletonDependency
{
    public const string Url = "http://omawww.sat.gob.mx/cifras_sat/Documents/Listado_Completo_69-B.csv";
    public const string Pagina = "https://www.gob.mx/sat/acciones-y-programas/notificacion-a-contribuyentes-con-operaciones-presuntamente-inexistentes-y-listados-definitivos-333336";

    public sealed record Registro(string Rfc, string Nombre, string Situacion);

    private volatile FrozenDictionary<string, Registro> _registros = FrozenDictionary<string, Registro>.Empty;

    public bool Disponible { get; private set; }

    /// <summary>«31 de diciembre de 2025»: hasta dónde trae información el listado, según su propio encabezado.</summary>
    public string? Corte { get; private set; }

    public DateTime? BajadaUtc { get; private set; }

    public int Total => _registros.Count;

    public Registro? Buscar(string? rfc) =>
        string.IsNullOrWhiteSpace(rfc) ? null : _registros.GetValueOrDefault(rfc.Trim().ToUpperInvariant());

    /// <summary>Carga el CSV tal como lo publica el SAT (Latin-1). Devuelve cuántos RFC leyó; con menos de 1,000 no reemplaza la lista.</summary>
    public int Cargar(byte[] csv, DateTime bajadaUtc)
    {
        var (registros, corte) = Leer(csv);
        if (registros.Count < 1000)
        {
            return registros.Count;     // un archivo cortado o una página de error: se queda la lista anterior
        }

        // Un RFC puede venir varias veces (presunto en un oficio, definitivo en otro): se queda el más grave.
        _registros = registros.GroupBy(r => r.Rfc).ToFrozenDictionary(g => g.Key, g => g.MinBy(r => Gravedad(r.Situacion))!);
        Corte = corte;
        BajadaUtc = bajadaUtc;
        Disponible = true;
        return registros.Count;
    }

    /// <summary>Qué quiere decir cada situación, para el cliente.</summary>
    public static (string Nivel, string Explicacion) Significado(string situacion) => situacion switch
    {
        "Definitivo" => ("grave",
            "El SAT lo declaró en definitiva como empresa que factura operaciones inexistentes (EFOS). Sus facturas no tienen efecto fiscal: no se deducen ni se acredita su IVA, salvo que demuestres que la operación sí existió (art. 69-B CFF, cuarto y quinto párrafos)."),
        "Presunto" => ("alerta",
            "El SAT presume que factura operaciones inexistentes; todavía puede desvirtuarlo. Ten a la mano la evidencia de que lo que compraste sí existió (contratos, entregas, pagos) y evita nuevas compras hasta que se aclare."),
        "Desvirtuado" => ("informativo", "Estuvo en la lista de presuntos, pero desvirtuó la presunción ante el SAT."),
        "Sentencia Favorable" => ("informativo", "Estuvo en la lista, pero obtuvo una sentencia favorable."),
        _ => ("informativo", situacion),
    };

    private static int Gravedad(string situacion) => situacion switch
    {
        "Definitivo" => 0,
        "Presunto" => 1,
        "Sentencia Favorable" => 2,
        "Desvirtuado" => 3,
        _ => 4,
    };

    internal static (List<Registro> Registros, string? Corte) Leer(byte[] csv)
    {
        var texto = Encoding.Latin1.GetString(csv);
        var corte = Regex.Match(texto, @"actualizada al (\d{1,2} de [a-záéíóú]+ de \d{4})", RegexOptions.IgnoreCase) is { Success: true } m
            ? m.Groups[1].Value
            : null;
        var registros = new List<Registro>();
        using var lector = new StringReader(texto);
        string? linea;
        while ((linea = lector.ReadLine()) != null)
        {
            // un campo entre comillas puede traer saltos de línea: se junta hasta cerrar las comillas
            while (linea.Count(ch => ch == '"') % 2 == 1 && lector.ReadLine() is { } sigue)
            {
                linea += " " + sigue;
            }

            var campos = Campos(linea);
            if (campos.Count < 4 || !int.TryParse(campos[0], out _))
            {
                continue;       // encabezados y notas
            }

            var rfc = campos[1].Trim().ToUpperInvariant();
            if (rfc.Length is 12 or 13)
            {
                registros.Add(new Registro(rfc, campos[2].Trim(), campos[3].Trim()));
            }
        }

        return (registros, corte);
    }

    /// <summary>Un renglón CSV con comillas («"A, S.A. DE C.V."»).</summary>
    private static List<string> Campos(string linea)
    {
        var campos = new List<string>();
        var sb = new StringBuilder();
        var comillas = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (c == '"')
            {
                if (comillas && i + 1 < linea.Length && linea[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    comillas = !comillas;
                }
            }
            else if (c == ',' && !comillas)
            {
                campos.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        campos.Add(sb.ToString());
        return campos;
    }
}
