using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace AuxiliarContable.Economia;

/// <summary>
/// El Índice Nacional de Precios al Consumidor (INPC) mensual, para quitarle la inflación a las ventas. La implementación
/// real (API SIE de Banxico, serie SP1) vive en el host y necesita el token <c>Banxico__Token</c>; no sale ningún dato
/// del cliente, solo se piden los índices.
/// </summary>
public interface IIndiceDePrecios
{
    bool EstaConfigurado { get; }

    /// <summary>Índice de cada mes (clave AAAAMM) desde enero de <paramref name="desdeAnio"/>. Lanza <see cref="IndiceNoDisponibleException"/>.</summary>
    Task<IReadOnlyDictionary<int, decimal>> InpcAsync(int desdeAnio, CancellationToken cancellationToken = default);
}

public class IndiceNoDisponibleException : Exception
{
    public IndiceNoDisponibleException(string mensaje, Exception? interna = null) : base(mensaje, interna)
    {
    }
}

/// <summary>Sin host (DbMigrator, tests) o sin token, no hay INPC.</summary>
[Dependency(TryRegister = true)]
[ExposeServices(typeof(IIndiceDePrecios))]
public class IndiceDePreciosSinConfigurar : IIndiceDePrecios, ISingletonDependency
{
    public bool EstaConfigurado => false;

    public Task<IReadOnlyDictionary<int, decimal>> InpcAsync(int desdeAnio, CancellationToken cancellationToken = default) =>
        throw new IndiceNoDisponibleException("No hay fuente del INPC en este proceso.");
}
