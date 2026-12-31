using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AuxiliarContable.Normativa.Dof;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;

namespace AuxiliarContable.Normativa;

/// <summary>
/// API pública del SIDOF (Secretaría de Gobernación): <c>/dof/sidof/notas/dd-MM-yyyy</c> trae las notas matutinas,
/// vespertinas y extraordinarias del día. Solo se piden índices públicos; nada del despacho sale del servidor.
/// </summary>
[ExposeServices(typeof(IDiarioOficial))]
public class SidofDiarioOficial : IDiarioOficial, ITransientDependency
{
    public const string NombreHttpClient = "sidof";
    public const string Base = "https://sidof.segob.gob.mx/dof/sidof/notas/";

    private static readonly (string Nodo, string Edicion)[] Ediciones =
        [("NotasMatutinas", "Matutina"), ("NotasVespertinas", "Vespertina"), ("NotasExtraordinarias", "Extraordinaria")];

    private readonly IHttpClientFactory _clientes;
    private readonly ILogger<SidofDiarioOficial> _logger;

    public SidofDiarioOficial(IHttpClientFactory clientes, ILogger<SidofDiarioOficial> logger)
    {
        _clientes = clientes;
        _logger = logger;
    }

    public async Task<IReadOnlyList<NotaPublicada>> NotasDelDiaAsync(DateOnly fecha, CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await _clientes.CreateClient(NombreHttpClient)
                .GetStringAsync(Base + fecha.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture), cancellationToken);
            return Leer(json, fecha);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            _logger.LogWarning(ex, "No se pudo leer el DOF del {Fecha}", fecha);
            return [];
        }
    }

    /// <summary>Las notas con título (las licitaciones y avisos sin título también vienen, como «… - REF:123»).</summary>
    public static IReadOnlyList<NotaPublicada> Leer(string json, DateOnly fecha)
    {
        var r = new List<NotaPublicada>();
        using var doc = JsonDocument.Parse(json);
        foreach (var (nodo, edicion) in Ediciones)
        {
            if (!doc.RootElement.TryGetProperty(nodo, out var lista) || lista.ValueKind != JsonValueKind.Array) continue;
            foreach (var n in lista.EnumerateArray())
            {
                if (!n.TryGetProperty("codNota", out var cod) || !cod.TryGetInt32(out var codNota)) continue;
                var titulo = Texto(n, "titulo");
                if (string.IsNullOrWhiteSpace(titulo)) continue;
                r.Add(new NotaPublicada(codNota, fecha, edicion, Texto(n, "codOrgaDos") ?? Texto(n, "nombreCodOrgaUno") ?? "", titulo.Trim()));
            }
        }

        return r;
    }

    private static string? Texto(JsonElement e, string nombre) =>
        e.TryGetProperty(nombre, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
