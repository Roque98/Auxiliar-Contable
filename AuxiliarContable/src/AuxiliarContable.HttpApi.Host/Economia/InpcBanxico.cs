using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.DependencyInjection;

namespace AuxiliarContable.Economia;

public class BanxicoOptions
{
    public const string Seccion = "Banxico";

    /// <summary>Token gratuito de la API SIE (https://www.banxico.org.mx/SieAPIRest/service/v1/token). En producción: Banxico__Token.</summary>
    public string? Token { get; set; }
}

/// <summary>
/// INPC mensual de la API SIE de Banxico (serie SP1, índice general, base 2a. quincena de julio de 2018 = 100). Se guarda
/// en memoria 12 horas: el INPC sale una vez al mes. Solo se piden índices; nada del cliente sale del servidor.
/// </summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IIndiceDePrecios))]
public class InpcBanxico : IIndiceDePrecios, ISingletonDependency
{
    public const string NombreHttpClient = "banxico-sie";
    public const string Serie = "SP1";

    private readonly IHttpClientFactory _clientes;
    private readonly BanxicoOptions _opciones;
    private readonly ILogger<InpcBanxico> _logger;
    private readonly SemaphoreSlim _candado = new(1, 1);
    private (int Desde, DateTime Hasta, IReadOnlyDictionary<int, decimal> Datos)? _cache;

    public InpcBanxico(IHttpClientFactory clientes, IOptions<BanxicoOptions> opciones, ILogger<InpcBanxico> logger)
    {
        _clientes = clientes;
        _opciones = opciones.Value;
        _logger = logger;
    }

    public bool EstaConfigurado => !string.IsNullOrWhiteSpace(_opciones.Token);

    public async Task<IReadOnlyDictionary<int, decimal>> InpcAsync(int desdeAnio, CancellationToken cancellationToken = default)
    {
        if (!EstaConfigurado)
        {
            throw new IndiceNoDisponibleException("Falta el token de Banxico (Banxico__Token).");
        }

        await _candado.WaitAsync(cancellationToken);
        try
        {
            if (_cache is { } c && c.Desde <= desdeAnio && c.Hasta > DateTime.UtcNow)
            {
                return c.Datos;
            }

            var url = $"https://www.banxico.org.mx/SieAPIRest/service/v1/series/{Serie}/datos/{desdeAnio}-01-01/{DateTime.UtcNow:yyyy-MM-dd}";
            using var peticion = new HttpRequestMessage(HttpMethod.Get, url);
            peticion.Headers.Add("Bmx-Token", _opciones.Token);
            peticion.Headers.Add("Accept", "application/json");
            string texto;
            try
            {
                using var respuesta = await _clientes.CreateClient(NombreHttpClient).SendAsync(peticion, cancellationToken);
                texto = await respuesta.Content.ReadAsStringAsync(cancellationToken);
                if (!respuesta.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Banxico SIE respondió {Codigo}", (int)respuesta.StatusCode);
                    throw new IndiceNoDisponibleException($"Banxico respondió {(int)respuesta.StatusCode}.");
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                throw new IndiceNoDisponibleException("Banxico no responde.", ex);
            }

            var datos = Leer(texto);
            if (datos.Count == 0)
            {
                throw new IndiceNoDisponibleException("Banxico no devolvió datos del INPC.");
            }

            _cache = (desdeAnio, DateTime.UtcNow.AddHours(12), datos);
            return datos;
        }
        finally
        {
            _candado.Release();
        }
    }

    /// <summary>{"bmx":{"series":[{"idSerie":"SP1","datos":[{"fecha":"01/01/2024","dato":"133.555"}]}]}}; «N/E» se salta.</summary>
    public static IReadOnlyDictionary<int, decimal> Leer(string json)
    {
        var res = new Dictionary<int, decimal>();
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("bmx", out var bmx) || !bmx.TryGetProperty("series", out var series))
        {
            return res;
        }

        foreach (var s in series.EnumerateArray())
        {
            if (!s.TryGetProperty("datos", out var datos) || datos.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var d in datos.EnumerateArray())
            {
                if (DateTime.TryParseExact(d.GetProperty("fecha").GetString(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f)
                    && decimal.TryParse(d.GetProperty("dato").GetString()?.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
                {
                    res[f.Year * 100 + f.Month] = v;
                }
            }
        }

        return res;
    }
}
