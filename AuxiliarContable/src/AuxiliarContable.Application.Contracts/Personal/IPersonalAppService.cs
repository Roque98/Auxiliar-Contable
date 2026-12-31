using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Personal;

/// <summary>
/// «Mi negocio › Personal»: los trabajadores de Nómina y el posible personal por contratar en una sola lista, con
/// puesto, área, tipo de contrato y lo que dice su CURP, para filtrar como en Excel.
/// </summary>
public interface IPersonalAppService : IApplicationService
{
    Task<PersonalDto> GetAsync(Guid organizacionId);

    /// <summary>Puesto, área, tipo de contrato y domicilio de un trabajador (no cambia su nómina).</summary>
    Task<PersonaDto> GuardarDatosLaboralesAsync(Guid organizacionId, Guid trabajadorId, DatosLaboralesDto entrada);

    Task<PersonaDto> GuardarCandidatoAsync(Guid organizacionId, GuardarCandidatoDto entrada);

    Task QuitarCandidatoAsync(Guid organizacionId, Guid candidatoId);
}

/// <summary>«Mi negocio › Contratos»: los contratos del negocio clasificados por con quién y de qué son.</summary>
public interface IContratosAppService : IApplicationService
{
    Task<ContratosDto> GetListAsync(Guid organizacionId);

    Task<ContratoDto> GuardarAsync(Guid organizacionId, GuardarContratoDto entrada);

    Task QuitarAsync(Guid organizacionId, Guid contratoId);
}

public class PersonalDto
{
    public List<PersonaDto> Personas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
    public bool PuedeEditar { get; set; }
}

public class PersonaDto
{
    public Guid Id { get; set; }

    /// <summary>trabajador o candidato.</summary>
    public string Tipo { get; set; } = "";

    public string Nombre { get; set; } = "";
    public string? Curp { get; set; }
    public string? Rfc { get; set; }
    public string? Nss { get; set; }
    public string? Puesto { get; set; }
    public string? Area { get; set; }
    public string? Domicilio { get; set; }
    public string? Telefono { get; set; }
    public string? Notas { get; set; }
    public string? TipoDeContrato { get; set; }
    public DateTime? FinDelContrato { get; set; }
    public DateTime? FechaIngreso { get; set; }
    public DateTime? FechaBaja { get; set; }

    /// <summary>por_contratar, a_prueba, capacitacion, determinado, indefinido, sin_dato o baja.</summary>
    public string Situacion { get; set; } = "";

    /// <summary>De la CURP.</summary>
    public DateOnly? Nacimiento { get; set; }
    public int? Edad { get; set; }
    public string? Sexo { get; set; }
    public string? EntidadDeNacimiento { get; set; }

    /// <summary>Días para que termine la prueba o el contrato (negativo: ya terminó).</summary>
    public int? DiasParaQueTermine { get; set; }

    public int Contratos { get; set; }
}

public class DatosLaboralesDto
{
    public string? Puesto { get; set; }
    /// <summary>Área o departamento («Area» lo reserva el enrutado de MVC).</summary>
    public string? AreaDeTrabajo { get; set; }
    public string? TipoDeContrato { get; set; }
    public DateTime? FinDelContrato { get; set; }
    public string? Domicilio { get; set; }
}

public class GuardarCandidatoDto
{
    public Guid? Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Curp { get; set; }
    public string? Rfc { get; set; }
    public string? Puesto { get; set; }
    /// <summary>Área o departamento («Area» lo reserva el enrutado de MVC).</summary>
    public string? AreaDeTrabajo { get; set; }
    public string? Telefono { get; set; }
    public string? Domicilio { get; set; }
    public string? Notas { get; set; }
}

public class ContratosDto
{
    public List<ContratoDto> Contratos { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
    public bool PuedeEditar { get; set; }

    /// <summary>Para elegir con quién: los trabajadores activos (id y nombre).</summary>
    public List<OpcionDto> Trabajadores { get; set; } = [];
}

public class OpcionDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
}

public class ContratoDto : GuardarContratoDto
{
    public string? NombreDelTrabajador { get; set; }
    public string? NombreDelDocumento { get; set; }

    /// <summary>vigente, por_vencer (30 días o menos), vencido o sin_fecha.</summary>
    public string Vigencia { get; set; } = "";
}

public class GuardarContratoDto
{
    public Guid? Id { get; set; }
    public string Titulo { get; set; } = "";
    public string Contraparte { get; set; } = "otro";
    public string Clase { get; set; } = "otro";
    public string? Rfc { get; set; }
    public string? NombreDeLaContraparte { get; set; }
    public Guid? TrabajadorId { get; set; }
    public DateTime? Inicio { get; set; }
    public DateTime? Fin { get; set; }
    public decimal? Monto { get; set; }
    public string? Periodicidad { get; set; }
    public Guid? DocumentoId { get; set; }
    public string? Notas { get; set; }
}
