using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// «Mi negocio → Platícame de tu negocio»: lo que el cliente cuenta de su negocio en sus palabras. Lo ve quien ve al
/// cliente; lo cambia quien puede subir (el cliente y el despacho). El asistente lo lee en cada plática.
/// </summary>
public interface IAcercaDelNegocioAppService : IApplicationService
{
    Task<AcercaDelNegocioDto> GetAsync(Guid organizacionId);

    /// <summary>Vacío lo borra.</summary>
    Task<AcercaDelNegocioDto> GuardarAsync(Guid organizacionId, GuardarAcercaDelNegocioDto entrada);
}

public class AcercaDelNegocioDto
{
    public string Texto { get; set; } = "";

    public int MaxTexto { get; set; }

    public bool PuedeEditar { get; set; }

    /// <summary>Cuándo se escribió o cambió por última vez; null si nunca.</summary>
    public DateTime? ActualizadoUtc { get; set; }
}

public class GuardarAcercaDelNegocioDto
{
    public string? Texto { get; set; }
}
