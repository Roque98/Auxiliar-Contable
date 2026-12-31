using System;
using System.Threading.Tasks;
using AuxiliarContable.Normativa.Dof;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.Threading;
using Volo.Abp.Uow;

namespace AuxiliarContable.Normativa;

/// <summary>Cada 3 horas lee el DOF (matutina, vespertina y extraordinarias) y guarda lo nuevo ya clasificado.</summary>
public class VigiaDelDofWorker : AsyncPeriodicBackgroundWorkerBase
{
    public VigiaDelDofWorker(AbpAsyncTimer timer, IServiceScopeFactory serviceScopeFactory)
        : base(timer, serviceScopeFactory)
    {
        Timer.Period = (int)TimeSpan.FromHours(3).TotalMilliseconds;
        Timer.RunOnStart = true;
    }

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var sp = workerContext.ServiceProvider;
        var mexico = TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City");
        var hoy = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, mexico));
        using var unidad = sp.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true);
        var nuevas = await sp.GetRequiredService<VigiaDelDof>().RevisarAsync(hoy);
        await unidad.CompleteAsync();
        if (nuevas > 0)
        {
            Logger.LogInformation("DOF: {Nuevas} notas nuevas", nuevas);
        }
    }
}
