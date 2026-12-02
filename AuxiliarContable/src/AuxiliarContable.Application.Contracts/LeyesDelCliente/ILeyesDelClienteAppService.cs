using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace AuxiliarContable.LeyesDelCliente;

/// <summary>
/// «Mis leyes»: el cliente sube las leyes estatales y municipales que le afectan (ley de ingresos, hacienda, código fiscal,
/// protección civil, comercio…); el motor las lee, busca lo que le toca según su perfil y propone hallazgos con su cita
/// literal. El despacho acepta o rechaza cada uno: un valor aceptado reemplaza al del sistema solo para ese cliente.
/// </summary>
public interface ILeyesDelClienteAppService : IApplicationService
{
    Task<MisLeyesDto> GetMisLeyesAsync(Guid organizacionId);

    /// <summary>Sube una ley en PDF. <paramref name="ambito"/>: estatal o municipal.</summary>
    Task<LeyDelClienteDto> SubirAsync(Guid organizacionId, IRemoteStreamContent archivo, string ambito, string? estado = null,
        string? municipio = null, string? materia = null);

    /// <summary>Quita la ley y sus hallazgos (los aceptados dejan de contar). El PDF se queda en la bóveda.</summary>
    Task EliminarAsync(Guid organizacionId, Guid id);

    /// <summary>Solo el despacho: vuelve a analizar aunque nada haya cambiado.</summary>
    Task ReanalizarAsync(Guid organizacionId, Guid id);

    /// <summary>Solo el despacho: acepta o rechaza un hallazgo.</summary>
    Task<HallazgoDeLeyDto> DecidirAsync(Guid organizacionId, Guid id, DecidirHallazgoDto input);

    Task<PreguntaSobreLeyesDto> PreguntarAsync(Guid organizacionId, PreguntarSobreLeyesDto input);

    /// <summary>Qué leyes estatales le tocan por su domicilio y su actividad (catálogo del motor, sin Claude), por qué, qué le
    /// piden y cuáles ya tenemos para usarlas sin subirlas. <paramref name="estado"/> y <paramref name="municipio"/> (nombre)
    /// sustituyen a los del domicilio fiscal: los usa el asistente cuando la persona le dice dónde está.</summary>
    Task<LeyesQueTeAplicanDto> GetQueTeAplicanAsync(Guid organizacionId, string? estado = null, string? municipio = null);

    /// <summary>Usa una ley que ya tenemos del estado del cliente (sin subir el PDF): entra a «Mis leyes» y se analiza igual.
    /// <paramref name="ley"/> es la clave del catálogo (salud, proteccion_civil…).</summary>
    Task<LeyDelClienteDto> UsarDeLaBibliotecaAsync(Guid organizacionId, string ley);

    /// <summary>
    /// Solo el despacho: las leyes que subieron los clientes (no las de la biblioteca) y cuáles hay que actualizar a mano
    /// (la ley de ingresos de un año pasado, o con más de un año sin revisar). Se actualizan subiendo la versión nueva en
    /// «Subir ley municipal» del cliente y quitando la vieja.
    /// </summary>
    Task<List<LeyPorActualizarDto>> GetPorActualizarAsync();
}

public class LeyesQueTeAplicanDto
{
    /// <summary>Clave del estado del domicilio fiscal (MOR, JAL…); null si no se sabe.</summary>
    public string? Estado { get; set; }

    public string? NombreDelEstado { get; set; }

    /// <summary>Municipio del domicilio fiscal (si se pudo saber): con él salen también las normas municipales.</summary>
    public string? Municipio { get; set; }

    /// <summary>Dónde están las versiones anteriores de la normativa del municipio.</summary>
    public string? HistoricoMunicipal { get; set; }

    /// <summary>cubierto (tenemos sus reglamentos), seleccionado (en proceso), no_cubierto, o null si no se supo el municipio.</summary>
    public string? CoberturaMunicipio { get; set; }

    /// <summary>Si su municipio no está cubierto: qué sí sabemos (federal y estatal) y que puede subir sus reglamentos.</summary>
    public string? AvisoMunicipal { get; set; }

    /// <summary>Cuando no se puede decir (sin domicilio, motor caído, estado sin ficha todavía).</summary>
    public string? Aviso { get; set; }

    /// <summary>Dónde están las versiones anteriores de las leyes del estado (para trabajar ejercicios pasados).</summary>
    public string? Historico { get; set; }

    public List<FuenteOficialDto> Fuentes { get; set; } = [];

    /// <summary>Lo que se tomó en cuenta del cliente: trabajadores, establecimiento, inmuebles…</summary>
    public List<string> Disparadores { get; set; } = [];

    /// <summary>Clave del bloque (A…G) -> título.</summary>
    public Dictionary<string, string> Bloques { get; set; } = [];

    public List<LeyQueTeAplicaDto> Leyes { get; set; } = [];
}

public class FuenteOficialDto
{
    public string Url { get; set; } = "";
    public string Que { get; set; } = "";
}

public class LeyQueTeAplicaDto
{
    /// <summary>Clave del catálogo (salud, proteccion_civil…).</summary>
    public string Id { get; set; } = "";

    /// <summary>Nombre genérico («Ley de salud»).</summary>
    public string Nombre { get; set; } = "";

    /// <summary>Nombre real en el estado («Ley de Salud del Estado de Morelos»).</summary>
    public string? NombreOficial { get; set; }

    public string Bloque { get; set; } = "";

    /// <summary>estatal o municipal.</summary>
    public string Ambito { get; set; } = "estatal";

    /// <summary>Solo las municipales: operar, inmueble o actividad.</summary>
    public string? Clasificacion { get; set; }

    public List<string> Motivos { get; set; } = [];
    public string? Pide { get; set; }

    /// <summary>local (la tenemos), pendiente (existe y falta), no_existe, federal, estatal, municipal o sin_ficha.</summary>
    public string Estatus { get; set; } = "";

    public string? UltimaReforma { get; set; }
    public string? Url { get; set; }
    public string? Nota { get; set; }

    /// <summary>¿La tenemos para usarla sin subirla?</summary>
    public bool Disponible { get; set; }

    /// <summary>Cambia cada año (ley de ingresos).</summary>
    public bool Anual { get; set; }

    /// <summary>Si ya está en «Mis leyes», su id.</summary>
    public Guid? EnMisLeyes { get; set; }

    /// <summary>Cuando no hay reglamento propio: otros reglamentos del lugar que tratan el tema y en qué artículos.</summary>
    public List<ReglamentoQueLoTrataDto> LoTratan { get; set; } = [];
}

/// <summary>Un reglamento del mismo lugar que regula un tema sin reglamento propio (p. ej. el Bando, para licencias).</summary>
public class ReglamentoQueLoTrataDto
{
    public string Nombre { get; set; } = "";

    /// <summary>«arts. 27, 126, 261».</summary>
    public string? Donde { get; set; }

    /// <summary>La norma del catálogo a la que pertenece ese reglamento, si es una.</summary>
    public string? Id { get; set; }
}

public class MisLeyesDto
{
    /// <summary>El mensaje que se le dice a quien entra al apartado.</summary>
    public string Mensaje { get; set; } = LeyesDelClienteConsts.Mensaje;

    /// <summary>Qué hace y qué no la plataforma (control de obligaciones; trámites presenciales solo en Morelos).</summary>
    public string Alcance { get; set; } = LeyesDelClienteConsts.Alcance;

    /// <summary>¿Quien mira es del despacho? (solo el despacho decide los hallazgos)</summary>
    public bool EsDelDespacho { get; set; }

    /// <summary>El estado del domicilio fiscal (clave), para proponerlo al subir.</summary>
    public string? EstadoDelCliente { get; set; }

    public List<LeyDelClienteDto> Leyes { get; set; } = [];
    public List<HallazgoDeLeyDto> Hallazgos { get; set; } = [];
    public List<PreguntaSobreLeyesDto> Preguntas { get; set; } = [];

    /// <summary>¿Hay algo leyéndose, analizándose o por contestar? (la pantalla vuelve a preguntar)</summary>
    public bool EnCurso { get; set; }
}

public class LeyPorActualizarDto
{
    public Guid Id { get; set; }
    public Guid OrganizacionId { get; set; }
    public string Cliente { get; set; } = "";
    public string Ambito { get; set; } = "";
    public string? Estado { get; set; }
    public string? Municipio { get; set; }
    public string Nombre { get; set; } = "";
    public DateTime Subida { get; set; }

    /// <summary>por_actualizar (seguro cambió), revisar (puede haber cambiado) o al_dia.</summary>
    public string Situacion { get; set; } = "";

    public string Motivo { get; set; } = "";
}

public class LeyDelClienteDto
{
    public Guid Id { get; set; }
    public Guid DocumentoId { get; set; }
    public string NombreDelArchivo { get; set; } = "";
    public string Ambito { get; set; } = "";
    public string? Estado { get; set; }
    public string? Municipio { get; set; }
    public string? Materia { get; set; }
    public string? Titulo { get; set; }

    /// <summary>Pendiente, Leyendo, Lista o Error.</summary>
    public string Lectura { get; set; } = "";

    public int? Paginas { get; set; }
    public int? PaginasConOcr { get; set; }
    public int? PaginasLeidas { get; set; }
    public int? Articulos { get; set; }

    /// <summary>sin_leer, por_analizar, analizada o error.</summary>
    public string Analisis { get; set; } = "";

    public string? Resumen { get; set; }
    public List<string> NoEncontrado { get; set; } = [];
    public List<string> Temas { get; set; } = [];
    public DateTime? AnalizadoUtc { get; set; }
    public string? Error { get; set; }
    public DateTime CreationTime { get; set; }

    /// <summary>Si salió de las leyes que ya tenemos del estado («MOR/salud») y no la subió el cliente.</summary>
    public string? Biblioteca { get; set; }

    /// <summary>Otro cliente ya había subido esta misma ley (el mismo PDF): ya la teníamos.</summary>
    public bool YaLaTeniamos { get; set; }
}

public class HallazgoDeLeyDto
{
    public Guid Id { get; set; }
    public Guid LeyId { get; set; }
    public string Tipo { get; set; } = "";
    public string? Tema { get; set; }
    public string Titulo { get; set; } = "";
    public string? Clave { get; set; }
    public string? Valor { get; set; }
    public decimal? ValorNumerico { get; set; }
    public string? ValorDelSistema { get; set; }
    public string? Condicion { get; set; }
    public string? Periodicidad { get; set; }
    public string? FechaLimite { get; set; }
    public string Articulo { get; set; } = "";
    public string? Etiqueta { get; set; }
    public int? Pagina { get; set; }
    public string Cita { get; set; } = "";
    public string? Explicacion { get; set; }

    /// <summary>Propuesto, Aceptado, Rechazado o Reemplazado.</summary>
    public string Decision { get; set; } = "";

    public DateTime? DecididoUtc { get; set; }

    /// <summary>De qué ley salió (título o nombre del archivo).</summary>
    public string? Ley { get; set; }
}

public class DecidirHallazgoDto
{
    public bool Aceptar { get; set; }
}

public class PreguntarSobreLeyesDto
{
    public string Pregunta { get; set; } = "";
}

public class PreguntaSobreLeyesDto
{
    public Guid Id { get; set; }
    public string Pregunta { get; set; } = "";

    /// <summary>Pendiente, Lista o Error.</summary>
    public string Estado { get; set; } = "";

    /// <summary>JSON del motor: encontrado, respuesta, citas, falta.</summary>
    public string? Respuesta { get; set; }

    public string? Error { get; set; }
    public DateTime CreationTime { get; set; }
}
