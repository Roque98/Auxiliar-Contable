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
