using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Establecimientos;

/// <summary>«Mi negocio › Establecimientos»: matriz, sucursales, bodegas y oficinas del negocio.</summary>
public interface IEstablecimientosAppService : IApplicationService
{
    Task<EstablecimientosDto> GetListAsync(Guid organizacionId);

    Task<EstablecimientoDto> GuardarAsync(Guid organizacionId, GuardarEstablecimientoDto entrada);

    Task QuitarAsync(Guid organizacionId, Guid establecimientoId);
}

public class EstablecimientosDto
{
    public List<EstablecimientoDto> Establecimientos { get; set; } = [];

    /// <summary>El domicilio fiscal de la constancia, para no capturarlo dos veces.</summary>
    public string? DomicilioFiscal { get; set; }
    public string? CodigoPostalFiscal { get; set; }

    public List<string> Avisos { get; set; } = [];
    public bool PuedeEditar { get; set; }
}

public class GuardarEstablecimientoDto
{
    public Guid? Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Tipo { get; set; } = "sucursal";
    public string? Domicilio { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Municipio { get; set; }
    public string? Estado { get; set; }
    public DateTime? Apertura { get; set; }
    public DateTime? Cierre { get; set; }
    public bool AvisoAlSat { get; set; }
    public string? Notas { get; set; }
}

public class EstablecimientoDto : GuardarEstablecimientoDto
{
    public bool Abierto { get; set; }
}
