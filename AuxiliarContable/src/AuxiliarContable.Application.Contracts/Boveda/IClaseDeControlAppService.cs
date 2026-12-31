using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Boveda;

/// <summary>
/// Control interno (Excel «Para claudio»): qué es cada archivo (ticket, nota de venta, reporte, contrato…). El sistema lo
/// propone con lo que leyó y el cliente lo confirma o lo corrige. Ver para leer; subir para confirmar.
/// </summary>
public interface IClaseDeControlAppService : IApplicationService
{
    Task<ClaseDeControlDto> GetClaseAsync(Guid organizacionId, Guid documentoId);

    Task<ClaseDeControlDto> ClasificarAsync(Guid organizacionId, Guid documentoId, string clase);
}

public class ClaseDeControlDto
{
    public Guid DocumentoId { get; set; }
    public string Nombre { get; set; } = "";

    /// <summary>Lo que el sistema cree que es (lo que se le pregunta «¿es correcto?»).</summary>
    public string ClaseDetectada { get; set; } = "otro";

    /// <summary>Lo que confirmó el cliente (null = todavía no).</summary>
    public string? Clase { get; set; }

    /// <summary>Lo que se leyó, en una frase («Ticket de gasolina por $850»).</summary>
    public string? LoQueLei { get; set; }
}
