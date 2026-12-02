using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;

namespace AuxiliarContable.MiNegocio;

/// <summary>Cada 30 s revisa lo «nuevo» que los clientes agregaron en «Mi negocio» (ver <see cref="RevisorDeLoQueCuenta"/>).</summary>
public class RevisorDeLoQueCuentaWorker : AsyncPeriodicBackgroundWorkerBase
{
    public RevisorDeLoQueCuentaWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = (int)TimeSpan.FromSeconds(30).TotalMilliseconds;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var hechas = await workerContext.ServiceProvider.GetRequiredService<RevisorDeLoQueCuenta>().ProcesarAsync();
        if (hechas > 0)
        {
            workerContext.ServiceProvider.GetRequiredService<ILogger<RevisorDeLoQueCuentaWorker>>()
                .LogInformation("Mi negocio: {Hechas} cosa(s) nueva(s) revisada(s).", hechas);
        }
    }
}
