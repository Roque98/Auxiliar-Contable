using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// «Mis facturas» (Excel «Para claudio»): cuándo se bajaron por última vez las facturas del SAT, si salió bien o falló y
/// cuándo toca la siguiente (cada 8 horas). Lo ve el cliente; ver al cliente basta.
/// </summary>
public interface IActualizacionDelSatAppService : IApplicationService
{
    Task<ActualizacionDelSatDto> GetAsync(Guid organizacionId);
}

public class ActualizacionDelSatDto
{
    /// <summary>Se bajan solas cada 8 horas (hay e.firma vigente y autorización).</summary>
    public bool Automatica { get; set; }

    /// <summary>Por qué no se bajan solas, en palabras para el cliente.</summary>
    public string? PorQueNo { get; set; }

    public DateTime? UltimaUtc { get; set; }

    /// <summary>nunca, en_proceso, al_dia, sin_facturas o fallo.</summary>
    public string Estado { get; set; } = "nunca";

    public string? Detalle { get; set; }
    public int Nuevas { get; set; }
    public DateTime? ProximaUtc { get; set; }
}
