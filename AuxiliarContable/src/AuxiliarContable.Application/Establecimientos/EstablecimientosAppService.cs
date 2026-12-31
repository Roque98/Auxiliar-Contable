using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Establecimientos;

[Authorize]
public class EstablecimientosAppService : AuxiliarContableAppService, IEstablecimientosAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Establecimiento, Guid> _establecimientos;
    private readonly IPerfilFiscalAppService _perfiles;

    public EstablecimientosAppService(Autorizador autorizador, IRepository<Establecimiento, Guid> establecimientos, IPerfilFiscalAppService perfiles)
    {
        _autorizador = autorizador;
        _establecimientos = establecimientos;
        _perfiles = perfiles;
    }

    public async Task<EstablecimientosDto> GetListAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var hoy = Clock.Now.Date;
        var perfil = await _perfiles.GetAsync(organizacionId);
        string? Campo(string clave) => perfil.Campos.FirstOrDefault(c => c.Clave == clave)?.Valor?.Trim() is { Length: > 0 } v ? v : null;
        var lista = (await _establecimientos.GetListAsync(e => e.OrganizacionId == organizacionId))
            .Select(e => Describir(e, hoy))
            .OrderByDescending(e => e.Abierto)
            .ThenBy(e => Array.IndexOf(Establecimiento.Tipos, e.Tipo))
            .ThenBy(e => e.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var dto = new EstablecimientosDto
        {
            Establecimientos = lista,
            DomicilioFiscal = Campo(CamposDelPerfil.DomicilioFiscal),
            CodigoPostalFiscal = Campo(CamposDelPerfil.CodigoPostal),
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
        };
        var sinAviso = lista.Count(e => e.Abierto && e.Tipo != "matriz" && !e.AvisoAlSat);
        if (sinAviso > 0)
        {
            dto.Avisos.Add($"{sinAviso} establecimiento(s) sin aviso de apertura ante el SAT marcado. El aviso se presenta dentro del mes siguiente a la apertura (CFF 27 y su reglamento, art. 29-VII y 30-IV).");
        }

        var estados = lista.Where(e => e.Abierto && e.Estado != null).Select(e => e.Estado!.ToUpperInvariant()).Distinct().Count();
        if (estados > 1)
        {
            dto.Avisos.Add($"Operas en {estados} estados: el impuesto sobre nómina y otros locales se pagan en cada estado según dónde trabaja el personal.");
        }

        return dto;
    }

    public async Task<EstablecimientoDto> GuardarAsync(Guid organizacionId, GuardarEstablecimientoDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (string.IsNullOrWhiteSpace(entrada.Nombre))
        {
            throw new UserFriendlyException("Ponle un nombre (por ejemplo «Sucursal centro»).");
        }

        Establecimiento e;
        if (entrada.Id is { } id)
        {
            e = await _establecimientos.FirstOrDefaultAsync(x => x.Id == id && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Establecimiento), id);
        }
        else
        {
            e = new Establecimiento(GuidGenerator.Create(), organizacionId);
        }

        e.Describir(entrada.Nombre, entrada.Tipo, entrada.Domicilio, entrada.CodigoPostal, entrada.Municipio, entrada.Estado,
            entrada.Apertura, entrada.Cierre, entrada.AvisoAlSat, entrada.Notas);
        if (entrada.Id is null)
        {
            await _establecimientos.InsertAsync(e, autoSave: true);
        }
        else
        {
            await _establecimientos.UpdateAsync(e, autoSave: true);
        }

        return Describir(e, Clock.Now.Date);
    }

    public async Task QuitarAsync(Guid organizacionId, Guid establecimientoId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var e = await _establecimientos.FirstOrDefaultAsync(x => x.Id == establecimientoId && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Establecimiento), establecimientoId);
        await _establecimientos.DeleteAsync(e, autoSave: true);
    }

    private static EstablecimientoDto Describir(Establecimiento e, DateTime hoy) => new()
    {
        Id = e.Id, Nombre = e.Nombre, Tipo = e.Tipo, Domicilio = e.Domicilio, CodigoPostal = e.CodigoPostal, Municipio = e.Municipio,
        Estado = e.Estado, Apertura = e.Apertura, Cierre = e.Cierre, AvisoAlSat = e.AvisoAlSat, Notas = e.Notas,
        Abierto = e.Cierre is null || e.Cierre.Value.Date > hoy,
    };
}
