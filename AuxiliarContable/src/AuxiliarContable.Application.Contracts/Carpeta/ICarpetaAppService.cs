using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace AuxiliarContable.Carpeta;

/// <summary>
/// «Carpeta»: el registrador físico del mes que arma el contador, en PDF tamaño carta para imprimir: portada, estados de
/// cuenta, INGRESOS y EGRESOS del día 1 al último (factura, ticket y ficha de la transacción con su captura) y lo
/// pendiente. Lo ve quien ve al cliente; se arma con lo que hay en ese momento.
/// </summary>
public interface ICarpetaAppService : IApplicationService
{
    Task<CarpetaDelMesDto> GetAsync(Guid organizacionId, int anio, int mes);

    Task<IRemoteStreamContent> GetPdfAsync(Guid organizacionId, int anio, int mes);
}

/// <summary>Lo que dice el lomo y el índice de la carpeta en pantalla.</summary>
public class CarpetaDelMesDto
{
    public string Cliente { get; set; } = "";
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int EstadosDeCuenta { get; set; }
    public int Ingresos { get; set; }
    public decimal TotalIngresos { get; set; }
    public int Egresos { get; set; }
    public decimal TotalEgresos { get; set; }
    public int Pendientes { get; set; }
    /// <summary>Documentos que entrarían (estados de cuenta, facturas, tickets y comprobantes, sin repetir).</summary>
    public int Documentos { get; set; }
}
