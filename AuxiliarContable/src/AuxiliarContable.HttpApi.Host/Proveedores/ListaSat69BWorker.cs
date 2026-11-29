using System;
using System.Net.Http;
using System.Threading.Tasks;
using AuxiliarContable.Proveedores;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;

namespace AuxiliarContable.HealthChecks;

/// <summary>
/// Baja una vez al día el listado completo del artículo 69-B que publica el SAT (CSV público, ~4.5 MB) y lo deja en
/// memoria (<see cref="ListaSat69B"/>). Corre al arrancar: después de cada despliegue la lista está en un par de
/// minutos. Si el SAT no responde, se queda la que había.
/// </summary>
public class ListaSat69BWorker : AsyncPeriodicBackgroundWorkerBase
{
    public ListaSat69BWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = (int)TimeSpan.FromHours(24).TotalMilliseconds;
        Timer.RunOnStart = true;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var lista = workerContext.ServiceProvider.GetRequiredService<ListaSat69B>();
        var log = workerContext.ServiceProvider.GetRequiredService<ILogger<ListaSat69BWorker>>();
        try
        {
            using var http = workerContext.ServiceProvider.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ListaSat69BWorker));
            http.Timeout = TimeSpan.FromMinutes(3);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("AuxiliarContable/1.0");
            var csv = await http.GetByteArrayAsync(ListaSat69B.Url);
            var leidos = lista.Cargar(csv, DateTime.UtcNow);
            log.LogInformation("Lista 69-B del SAT: {Leidos} contribuyentes (corte {Corte}).", leidos, lista.Corte);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            log.LogWarning("No se pudo bajar la lista 69-B del SAT: {Mensaje}. Se queda la anterior ({Total}).", ex.Message, lista.Total);
        }
    }
}
