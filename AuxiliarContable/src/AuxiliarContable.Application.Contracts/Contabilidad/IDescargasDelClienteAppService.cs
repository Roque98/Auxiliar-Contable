using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// «Mi información › Facturas»: el cliente baja sus facturas del SAT sin pasar por la mesa del despacho.
/// <list type="bullet">
/// <item><b>Descargador SAT</b>: dice qué bajar (mes o días, emitidas y/o recibidas) y da su RFC y contraseña del SAT
/// (CIEC); el despacho entra al portal con el Descargador 1 y lo baja.</item>
/// <item><b>Descarga automática</b>: con la e.firma que ya está en «Datos y accesos › Contraseñas», la plataforma la pide
/// al servicio oficial del SAT y entra sola, sin volver a pedir datos.</item>
/// </list>
/// Por cualquier camino una factura que ya estaba (mismo folio fiscal) no entra dos veces.
/// </summary>
public interface IDescargasDelClienteAppService : IApplicationService
{
    /// <summary>Qué hay ya del año (por mes, emitidas y recibidas) y cómo van las descargas pedidas.</summary>
    Task<DescargasDelClienteDto> GetAsync(Guid organizacionId, int anio);

    /// <summary>Descargador SAT: guarda la CIEC (si la manda) y le pide al despacho que baje lo elegido.</summary>
    Task<DescargasDelClienteDto> PedirAlDespachoAsync(Guid organizacionId, PedidoDeDescargaDto input);

    /// <summary>Descarga automática con la e.firma guardada: se pide ya al SAT y las facturas entran solas.</summary>
    Task<DescargasDelClienteDto> DescargarAhoraAsync(Guid organizacionId, PedidoDeDescargaDto input);

    /// <summary>Pregunta ya al SAT por las descargas automáticas en proceso y baja lo que esté listo.</summary>
    Task<DescargasDelClienteDto> RevisarAsync(Guid organizacionId, int anio);
}

public class PedidoDeDescargaDto
{
    public int Anio { get; set; }

    /// <summary>1 a 12. Con <see cref="DiaDesde"/> y <see cref="DiaHasta"/> solo esos días de ese mes.</summary>
    public int Mes { get; set; }

    public int? DiaDesde { get; set; }
    public int? DiaHasta { get; set; }

    public bool Emitidas { get; set; } = true;
    public bool Recibidas { get; set; } = true;

    /// <summary>Solo Descargador SAT: el RFC con el que se entra al portal (si se manda la contraseña).</summary>
    public string? Rfc { get; set; }

    /// <summary>Solo Descargador SAT: la contraseña del SAT (CIEC). Se guarda cifrada en Contraseñas; nunca se devuelve.</summary>
    [Volo.Abp.Auditing.DisableAuditing]
    public string? Contrasena { get; set; }

    /// <summary>Autoriza que el despacho guarde y use su contraseña para bajar sus facturas.</summary>
    public bool Consentimiento { get; set; }

    public string? Nota { get; set; }
}

public class DescargasDelClienteDto
{
    public int Anio { get; set; }

    /// <summary>Ya hay una CIEC guardada en Contraseñas (no se dice cuál).</summary>
    public bool TieneCiec { get; set; }

    public string? RfcDeLaCiec { get; set; }

    /// <summary>La plataforma puede bajar sola con la e.firma (el servidor lo tiene encendido y la e.firma sirve).</summary>
    public bool AutomaticaDisponible { get; set; }

    /// <summary>Por qué no se puede bajar sola (null si sí se puede).</summary>
    public string? ProblemaDeLaAutomatica { get; set; }

    public string? Aviso { get; set; }

    /// <summary>Enero a diciembre: cuántas facturas ya están en el sistema.</summary>
    public List<FacturasDelMesEnElSistemaDto> Meses { get; set; } = [];

    /// <summary>Lo que se le pidió al despacho con el Descargador SAT (lo más reciente primero).</summary>
    public List<PedidoAlDespachoDto> Pedidos { get; set; } = [];

    /// <summary>Las descargas automáticas (lo más reciente primero).</summary>
    public List<SolicitudDeDescargaMasivaDto> Automaticas { get; set; } = [];
}

public class FacturasDelMesEnElSistemaDto
{
    public int Mes { get; set; }
    public int Emitidas { get; set; }
    public int Recibidas { get; set; }

    /// <summary>Facturas del mes que aún no se leen (no se sabe si son emitidas o recibidas).</summary>
    public int SinLeer { get; set; }

    public int Canceladas { get; set; }

    /// <summary>Cuándo entró la última.</summary>
    public DateTime? UltimaUtc { get; set; }
}

public class PedidoAlDespachoDto
{
    public Guid Id { get; set; }
    public string Texto { get; set; } = "";

    /// <summary>Pendiente, Atendida o Rechazada.</summary>
    public string Estado { get; set; } = "";

    public string? Respuesta { get; set; }
    public DateTime CreadoUtc { get; set; }
    public DateTime? AtendidoUtc { get; set; }
}
