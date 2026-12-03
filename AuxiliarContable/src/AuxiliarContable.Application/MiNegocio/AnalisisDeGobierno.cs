using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AuxiliarContable.Permisos;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Ventas a gobierno y cuánto tarda en pagar (sin IA). No hay padrón oficial de RFC de entes públicos y el régimen 603
/// también lo usan asociaciones y donatarias, así que se reconoce por el NOMBRE (municipio, ayuntamiento, gobierno del
/// estado, secretaría, Pemex, CFE, IMSS…) y lo que diga el despacho o el cliente manda. Plazos de ley: adquisiciones 17 días
/// hábiles desde que se verifica la factura (LAASSP art. 73, ≈ <see cref="DiasAdquisiciones"/> naturales); obra pública
/// 20 días naturales desde que se autoriza la estimación (LOPSRM art. 54).
/// </summary>
public static class AnalisisDeGobierno
{
    public const int DiasAdquisiciones = 24;
    public const int DiasObra = 20;

    /// <summary>Por arriba de este % de las ventas, la dependencia de gobierno pesa (método, a calibrar).</summary>
    public const decimal PorcentajeQueAlerta = 30m;

    public static readonly DateOnly Elecciones2027 = new(2027, 6, 6);

    public const string Federal = "federal";
    public const string Estatal = "estatal";
    public const string Municipal = "municipal";
    public const string Paraestatal = "paraestatal";
    public const string Publico = "publico";

    private static readonly (string Nivel, Regex Re)[] Reglas =
    [
        (Paraestatal, new(@"\bpetroleos mexicanos\b|\bpemex\b|comision federal de electricidad|\bcfe\b|aeropuertos y servicios auxiliares|\bdiconsa\b|\bliconsa\b|\bsegalmex\b|caminos y puentes federales|\bcapufe\b", RegexOptions.CultureInvariant)),
        (Municipal, new(@"\bmunicipio\b|\bayuntamiento\b|\bmunicipal\b|\bh ayuntamiento\b|presidencia municipal|tesoreria municipal|sistema de agua potable|organismo operador", RegexOptions.CultureInvariant)),
        (Estatal, new(@"gobierno del estado|poder ejecutivo del estado|secretaria de hacienda del estado|\bdel estado de\b.*\b(secretaria|instituto|comision|servicios de salud|consejo|universidad)\b|^(secretaria|instituto|comision|servicios de salud|consejo|sistema para el desarrollo integral de la familia|universidad autonoma)\b.*\bdel estado\b|congreso del estado|poder judicial del estado|tribunal superior de justicia", RegexOptions.CultureInvariant)),
        (Federal, new(@"gobierno federal|poder ejecutivo federal|\bsecretaria de (la defensa|marina|hacienda y credito publico|salud|educacion publica|bienestar|gobernacion|energia|economia|comunicaciones|infraestructura|agricultura|medio ambiente|cultura|turismo|trabajo|seguridad)|instituto mexicano del seguro social|\bimss\b|\bissste\b|instituto de seguridad y servicios sociales|\binfonavit\b|guardia nacional|camara de diputados|senado de la republica|suprema corte|servicio de administracion tributaria|\bconagua\b|comision nacional del agua", RegexOptions.CultureInvariant)),
        (Publico, new(@"\bdif\b|sistema para el desarrollo integral de la familia|\bpoder (ejecutivo|legislativo|judicial)\b|\bsecretaria de\b|\binstituto (estatal|nacional|municipal)\b|\bfiscalia\b|\btribunal\b|\buniversidad autonoma\b|\borganismo publico\b|\bdescentralizado\b", RegexOptions.CultureInvariant)),
    ];

    /// <summary>El nivel de gobierno por el nombre; null si no parece ente público. Una persona física (RFC de 13) nunca lo es.</summary>
    public static string? NivelDe(string? nombre, string? rfc)
    {
        if ((rfc ?? "").Trim().Length == 13)
        {
            return null;
        }

        var t = CatalogoDePermisos.Normalizar(nombre);
        return t.Length == 0 ? null : Reglas.FirstOrDefault(r => r.Re.IsMatch(t)).Nivel;
    }

    public sealed record Cliente(string Rfc, string Nombre, decimal Ventas, decimal Saldo, decimal Vencido, int? DiasDeCobro, string? Declarado);

    public sealed record DeGobierno(string Rfc, string Nombre, string Nivel, bool Declarado, decimal Ventas, decimal Porcentaje, decimal Saldo,
        decimal Vencido, int? DiasDeCobro, int PlazoDeLey, int? DiasDeMas);

    public sealed record Resultado(decimal Ventas, decimal Porcentaje, Dictionary<string, decimal> PorNivel, decimal Saldo, decimal Vencido,
        int? DiasPromedio, int PlazoDeLey, List<DeGobierno> Clientes);

    /// <param name="declarado">Por cliente, lo que dijo el despacho o el cliente: un nivel, o «no».</param>
    /// <param name="obra">El negocio es constructor (SCIAN 23): el plazo de referencia es el de obra pública.</param>
    public static Resultado? Calcular(IEnumerable<Cliente> clientes, decimal ventasDelAnio, bool obra)
    {
        var plazo = obra ? DiasObra : DiasAdquisiciones;
        var lista = new List<DeGobierno>();
        foreach (var c in clientes)
        {
            var declarado = c.Declarado is { Length: > 0 };
            var nivel = declarado ? (c.Declarado == "no" ? null : c.Declarado) : NivelDe(c.Nombre, c.Rfc);
            if (nivel is null)
            {
                continue;
            }

            lista.Add(new DeGobierno(c.Rfc, c.Nombre, nivel, declarado, Math.Round(c.Ventas, 2),
                ventasDelAnio > 0 ? Math.Round(c.Ventas / ventasDelAnio * 100, 1) : 0, Math.Round(c.Saldo, 2), Math.Round(c.Vencido, 2),
                c.DiasDeCobro, plazo, c.DiasDeCobro is { } d ? d - plazo : null));
        }

        if (lista.Count == 0)
        {
            return null;
        }

        var ventas = lista.Sum(x => x.Ventas);
        var conDias = lista.Where(x => x.DiasDeCobro != null && x.Ventas > 0).ToList();
        int? promedio = conDias.Count == 0 ? null : (int)Math.Round(conDias.Sum(x => x.DiasDeCobro!.Value * x.Ventas) / conDias.Sum(x => x.Ventas));
        return new Resultado(ventas, ventasDelAnio > 0 ? Math.Round(ventas / ventasDelAnio * 100, 1) : 0,
            lista.GroupBy(x => x.Nivel).ToDictionary(g => g.Key, g => ventasDelAnio > 0 ? Math.Round(g.Sum(x => x.Ventas) / ventasDelAnio * 100, 1) : 0),
            lista.Sum(x => x.Saldo), lista.Sum(x => x.Vencido), promedio, plazo, lista.OrderByDescending(x => x.Ventas).ToList());
    }
}
