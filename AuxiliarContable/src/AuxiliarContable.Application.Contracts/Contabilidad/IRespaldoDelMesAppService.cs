using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// El respaldo del mes del despacho (Mesa de trabajo): un Excel formulado con las pólizas, los auxiliares, la balanza,
/// los estados financieros, las notas y la conciliación bancaria, ligados con fórmulas. Sale igual si el cliente subió todo día a día o el auxiliar lo cargó al cierre.
/// Solo el equipo del despacho.
/// </summary>
public interface IRespaldoDelMesAppService : IApplicationService
{
    Task<IRemoteStreamContent> GetExcelAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// Todo el mes en un .zip: el Excel del respaldo, los XML de la contabilidad electrónica (catálogo, balanza y
    /// pólizas), el archivo de carga de la DIOT, los estados financieros en PDF y un LEEME con lo que trae y lo que faltó.
    /// </summary>
    Task<IRemoteStreamContent> GetPaqueteAsync(Guid organizacionId, int anio, int mes);
}
