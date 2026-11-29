using System;
using System.Threading.Tasks;
using AuxiliarContable.Proveedores;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace AuxiliarContable.HealthChecks;

/// <summary>
/// Cada diez minutos pasa los conceptos de los CFDI nuevos a la tabla de renglones (precio por producto en «Mi negocio»).
/// De a mil por vuelta para no cargar el servidor; lo atrasado se va poniendo al día solo.
/// </summary>
public class LectorDeRenglonesWorker : AsyncPeriodicBackgroundWorkerBase
{
    public LectorDeRenglonesWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = (int)TimeSpan.FromMinutes(10).TotalMilliseconds;
        Timer.RunOnStart = true;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var log = workerContext.ServiceProvider.GetRequiredService<ILogger<LectorDeRenglonesWorker>>();
        try
        {
            using var unidad = workerContext.ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true);
            var leidos = await workerContext.ServiceProvider.GetRequiredService<LectorDeRenglones>().LeerPendientesAsync(null, 1000);
            await unidad.CompleteAsync();
            if (leidos > 0)
            {
                log.LogInformation("Renglones de CFDI: {Leidos} documento(s) leídos.", leidos);
            }
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "No se pudieron leer los renglones de los CFDI.");
        }
    }
}
