using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Contabilidad;

[Authorize]
public class ActualizacionDelSatAppService : AuxiliarContableAppService, IActualizacionDelSatAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<SolicitudDeDescargaMasiva, Guid> _solicitudes;
    private readonly DescargadorMasivo _descargador;

    public ActualizacionDelSatAppService(Autorizador autorizador, IRepository<SolicitudDeDescargaMasiva, Guid> solicitudes,
        DescargadorMasivo descargador)
    {
        _autorizador = autorizador;
        _solicitudes = solicitudes;
        _descargador = descargador;
    }

    public async Task<ActualizacionDelSatDto> GetAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var problema = _descargador.EstaConfigurado ? await _descargador.ProblemaConLaEfirmaAsync(organizacionId) : "apagada";
        var consulta = (await _solicitudes.GetQueryableAsync())
            .Where(s => s.OrganizacionId == organizacionId)
            .OrderByDescending(s => s.SolicitadaUtc)
            .Take(2);
        var ultimas = await AsyncExecuter.ToListAsync(consulta);
        return Describir(problema, ultimas.ToArray(), DescargadorMasivo.CadaCuantoElMesEnCurso);
    }

    /// <summary>La última vuelta son las solicitudes (emitidas y recibidas) pedidas juntas, con minutos de diferencia.</summary>
    public static ActualizacionDelSatDto Describir(string? problema, SolicitudDeDescargaMasiva[] ultimas, TimeSpan cadaCuanto)
    {
        var dto = new ActualizacionDelSatDto
        {
            Automatica = problema == null,
            PorQueNo = problema == null ? null
                : problema == "apagada" ? "La descarga automática del SAT todavía no está encendida; el despacho baja tus facturas."
                : problema.Contains("venció") ? "Tu e.firma ya venció: compártele la nueva al despacho para que tus facturas se bajen solas."
                : "Para que tus facturas se bajen solas del SAT cada 8 horas, el despacho necesita tu e.firma (en Credenciales) y tu autorización.",
        };
        if (ultimas.Length == 0)
        {
            return dto;
        }

        var primera = ultimas[0];
        var vuelta = ultimas.Where(s => (primera.SolicitadaUtc - s.SolicitadaUtc).Duration() < TimeSpan.FromMinutes(10)).ToList();
        dto.UltimaUtc = primera.SolicitadaUtc;
        dto.Nuevas = vuelta.Sum(s => s.Nuevas);
        dto.ProximaUtc = dto.Automatica ? primera.SolicitadaUtc + cadaCuanto : null;
        var fallida = vuelta.FirstOrDefault(s => s.Estado == EstadoDeDescargaMasiva.Rechazada);
        if (fallida != null)
        {
            dto.Estado = "fallo";
            dto.Detalle = fallida.Mensaje;
        }
        else if (vuelta.Any(s => s.Estado == EstadoDeDescargaMasiva.EnProceso))
        {
            dto.Estado = "en_proceso";
            dto.Detalle = "El SAT está armando el paquete; se baja solo en cuanto esté listo.";
        }
        else if (vuelta.All(s => s.Estado == EstadoDeDescargaMasiva.SinFacturas))
        {
            dto.Estado = "sin_facturas";
        }
        else
        {
            dto.Estado = "al_dia";
        }

        return dto;
    }
}
