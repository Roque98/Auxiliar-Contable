using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Nomina;

/// <summary>
/// «Mi información › Nómina» (Excel «Para claudio»): todo lo de nómina en un solo lugar, primero «Información en
/// general» (lo que afecta a todos) y luego por trabajador, cada documento con su materia (LFT, LISR, IMSS, INFONAVIT,
/// FONACOT, previsión social, otros), periodo y fundamento. Los recibos timbrados (CFDI tipo N) entran solos.
/// Ver al cliente para leer; subir para corregir.
/// </summary>
public interface IExpedienteDeNominaAppService : IApplicationService
{
    Task<ExpedienteDeNominaDto> GetExpedienteAsync(Guid organizacionId, int anio);

    Task<ExpedienteDeNominaDto> ClasificarAsync(Guid organizacionId, Guid documentoId, ClasificarDocumentoDeNominaDto input);
}

public class ExpedienteDeNominaDto
{
    public int Anio { get; set; }
    public List<TrabajadorDelExpedienteDto> Trabajadores { get; set; } = [];
    public List<DocumentoDeNominaDto> Documentos { get; set; } = [];
    public bool PuedeEditar { get; set; }
}

public class TrabajadorDelExpedienteDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    public string? Rfc { get; set; }
    public string? Puesto { get; set; }
    public bool Activo { get; set; }
}

public class DocumentoDeNominaDto
{
    public Guid DocumentoId { get; set; }
    public string Nombre { get; set; } = "";
    public DateTime Fecha { get; set; }

    /// <summary>Null = «Información en general».</summary>
    public Guid? TrabajadorId { get; set; }

    public string Materia { get; set; } = "";
    public string? Detalle { get; set; }
    public string? Periodo { get; set; }
    public string? Fundamento { get; set; }

    /// <summary>sistema, usuario o cfdi (recibo timbrado: no se corrige aquí).</summary>
    public string Origen { get; set; } = "";

    public string? Nota { get; set; }
    public decimal? Importe { get; set; }
}

public class ClasificarDocumentoDeNominaDto
{
    public string Materia { get; set; } = "";
    public string? Detalle { get; set; }
    public string? Periodo { get; set; }

    /// <summary>Vacío = «Información en general».</summary>
    public List<Guid> Trabajadores { get; set; } = [];

    public string? Nota { get; set; }
}
