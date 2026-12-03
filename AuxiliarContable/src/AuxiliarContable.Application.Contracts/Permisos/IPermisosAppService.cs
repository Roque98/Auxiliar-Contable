using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Permisos;

/// <summary>Qué permisos, licencias y trámites le tocan al negocio por su giro y su municipio (por ahora, Morelos).</summary>
public interface IPermisosAppService : IApplicationService
{
    /// <summary>Con <paramref name="giro"/> o <paramref name="municipio"/> se consulta otro (clave del giro, clave INEGI o nombre).</summary>
    Task<PermisosDelNegocioDto> GetAsync(Guid organizacionId, string? giro = null, string? municipio = null);

    /// <summary>Guarda el giro y el municipio con que se calculan sus permisos (vacío: los del perfil).</summary>
    Task<PermisosDelNegocioDto> ElegirAsync(Guid organizacionId, ElegirGiroYMunicipioDto entrada);

    /// <summary>Alta o cambio de un permiso o de una multa. Si lo captura el despacho queda confirmado; si es el cliente, por confirmar.</summary>
    Task<PermisosDelNegocioDto> GuardarRegistroAsync(Guid organizacionId, GuardarRegistroDePermisoDto entrada);

    /// <summary>El despacho confirma lo que subió el cliente.</summary>
    Task<PermisosDelNegocioDto> ConfirmarRegistroAsync(Guid organizacionId, string registroId);

    Task<PermisosDelNegocioDto> QuitarRegistroAsync(Guid organizacionId, string registroId);
}

public class ElegirGiroYMunicipioDto
{
    public string? Giro { get; set; }
    public string? Municipio { get; set; }
}

public class GuardarRegistroDePermisoDto
{
    /// <summary>Vacío para uno nuevo.</summary>
    public string? Id { get; set; }

    /// <summary>M-FUNC, M-PC, E12… del catálogo, OTRO o MULTA.</summary>
    public string Clave { get; set; } = "";

    /// <summary>Solo para OTRO y MULTA (en los del catálogo se toma su nombre).</summary>
    public string? Nombre { get; set; }

    public string? Folio { get; set; }
    public DateOnly? Emitido { get; set; }

    /// <summary>Hasta cuándo vale; en una multa o sello, la fecha en que se notificó.</summary>
    public DateOnly? Vence { get; set; }

    public Guid? DocumentoId { get; set; }
    public string? Nota { get; set; }

    /// <summary>Multa o sello: ya se presentó el recurso o se pagó.</summary>
    public bool Atendida { get; set; }
}

public class RegistroDePermisoDto
{
    public string Id { get; set; } = "";
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? Folio { get; set; }
    public DateOnly? Emitido { get; set; }
    public DateOnly? Vence { get; set; }

    /// <summary>La fecha que importa: el vencimiento o, en una multa sin atender, el último día del recurso.</summary>
    public DateOnly? Limite { get; set; }

    public int? Dias { get; set; }

    /// <summary>vencido, por_vencer (60 días o menos), vigente o sin_fecha.</summary>
    public string Estado { get; set; } = "";

    public Guid? DocumentoId { get; set; }
    public string CapturadoPor { get; set; } = "";
    public bool Confirmado { get; set; }
    public string? Nota { get; set; }
    public bool Atendida { get; set; }
}

public class PermisosDelNegocioDto
{
    /// <summary>Hay catálogo para su estado (por ahora solo Morelos).</summary>
    public bool Cubierto { get; set; }

    public string? Nota { get; set; }
    public string Estado { get; set; } = "";
    public string? MunicipioInegi { get; set; }
    public string? Municipio { get; set; }

    /// <summary>El municipio salió del domicilio fiscal (no lo eligió la persona).</summary>
    public bool MunicipioDelDomicilio { get; set; }

    public string? Giro { get; set; }
    public string? GiroNombre { get; set; }

    /// <summary>La actividad de la constancia de la que salió el giro (vacío si lo eligió la persona).</summary>
    public string? Actividad { get; set; }

    public decimal Uma { get; set; }
    public List<PermisoDto> Municipales { get; set; } = [];
    public List<PermisoDto> Estatales { get; set; } = [];

    /// <summary>Lo mínimo de pago único para abrir (funcionamiento, PC, ambiental, uso de suelo, sanitario), en UMA; con y sin alcohol.</summary>
    public decimal? AperturaSinAlcoholUma { get; set; }

    public decimal? AperturaConAlcoholUma { get; set; }

    /// <summary>Desde qué superficie se pide impacto ambiental estatal para el giro.</summary>
    public string? ImpactoAmbiental { get; set; }

    /// <summary>Temas que se revisan aparte según el giro (bodega, anuncio, sonido…).</summary>
    public string? TemasAparte { get; set; }

    public string Fuente { get; set; } = "";
    public List<OpcionDePermisosDto> Giros { get; set; } = [];
    public List<OpcionDePermisosDto> Municipios { get; set; } = [];

    /// <summary>Lo que el negocio tiene registrado (permisos, multas), lo más urgente primero.</summary>
    public List<RegistroDePermisoDto> Registros { get; set; } = [];

    public bool PuedeEditar { get; set; }

    /// <summary>Quien mira es del despacho: lo que guarde queda confirmado y puede confirmar lo del cliente.</summary>
    public bool EsDespacho { get; set; }

    /// <summary>Sus facturas de compra de los últimos doce meses tienen cerveza, vino o licor.</summary>
    public bool CompraAlcohol { get; set; }

    /// <summary>Tiene registrada una licencia de alcohol vigente.</summary>
    public bool TieneLicenciaDeAlcohol { get; set; }

    /// <summary>Del catálogo, los que no tienen ningún registro (aún no sabemos si los tiene).</summary>
    public List<string> SinRegistro { get; set; } = [];
}

public class PermisoDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Autoridad { get; set; } = "";
    public string Periodicidad { get; set; } = "";

    /// <summary>El concepto de cobro como lo dice la ley (o la cuota, en las estatales).</summary>
    public string Concepto { get; set; } = "";

    public decimal? UmaMin { get; set; }
    public decimal? UmaMax { get; set; }
    public decimal? PesosMin { get; set; }
    public decimal? PesosMax { get; set; }
    public string Fundamento { get; set; } = "";

    /// <summary>Obligatorio aunque la ley no le ponga cuota: la prueba es el documento, no un pago.</summary>
    public bool SinCuota { get; set; }

    /// <summary>Solo si vende alcohol (giros donde es opcional).</summary>
    public bool SoloSiVendeAlcohol { get; set; }

    /// <summary>Quién está obligado o una aclaración.</summary>
    public string? Nota { get; set; }
}

public class OpcionDePermisosDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
}
