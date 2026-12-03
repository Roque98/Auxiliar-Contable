using System;
using System.Threading.Tasks;
using AuxiliarContable.Permisos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace AuxiliarContable.Contabilidad;

/// <summary>Cada 12 horas, los avisos del calendario de permisos en la campana (<see cref="AvisosDePermisos"/>).</summary>
public class AvisosDePermisosWorker : AsyncPeriodicBackgroundWorkerBase
{
    public AvisosDePermisosWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = (int)TimeSpan.FromHours(12).TotalMilliseconds;
        Timer.RunOnStart = true;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var sp = workerContext.ServiceProvider;
        using var unidad = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true);
        var dejados = await sp.GetRequiredService<AvisosDePermisos>().PrepararAsync(DateTime.UtcNow);
        await unidad.CompleteAsync();
        if (dejados > 0)
        {
            Logger.LogInformation("Avisos de permisos: {Avisos}", dejados);
        }
    }
}
