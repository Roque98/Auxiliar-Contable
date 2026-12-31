using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Documentos;
using AuxiliarContable.Nomina;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Personal;

[Authorize]
public class ContratosAppService : AuxiliarContableAppService, IContratosAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Contrato, Guid> _contratos;
    private readonly IRepository<Trabajador, Guid> _trabajadores;
    private readonly IRepository<Documento, Guid> _documentos;

    public ContratosAppService(Autorizador autorizador, IRepository<Contrato, Guid> contratos, IRepository<Trabajador, Guid> trabajadores,
        IRepository<Documento, Guid> documentos)
    {
        _autorizador = autorizador;
        _contratos = contratos;
        _trabajadores = trabajadores;
        _documentos = documentos;
    }

    public async Task<ContratosDto> GetListAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var hoy = DateOnly.FromDateTime(Clock.Now);
        var trabajadores = await _trabajadores.GetListAsync(t => t.OrganizacionId == organizacionId);
        var contratos = await _contratos.GetListAsync(c => c.OrganizacionId == organizacionId);
        var ids = contratos.Where(c => c.DocumentoId != null).Select(c => c.DocumentoId!.Value).ToList();
        var nombres = ids.Count == 0 ? [] : (await _documentos.GetListAsync(d => ids.Contains(d.Id) && d.OrganizacionId == organizacionId))
            .ToDictionary(d => d.Id, d => d.NombreOriginal);
        var dto = new ContratosDto
        {
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
            Trabajadores = trabajadores.Where(t => t.FechaBaja == null).OrderBy(t => t.NombreCompleto)
                .Select(t => new OpcionDto { Id = t.Id, Nombre = t.NombreCompleto }).ToList(),
            Contratos = contratos
                .Select(c => Describir(c, hoy, trabajadores.FirstOrDefault(t => t.Id == c.TrabajadorId)?.NombreCompleto,
                    c.DocumentoId is { } d ? nombres.GetValueOrDefault(d) : null))
                .OrderBy(c => c.Vigencia switch { "por_vencer" => 0, "vencido" => 1, _ => 2 })
                .ThenBy(c => c.Titulo, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
        };
        var porVencer = dto.Contratos.Count(c => c.Vigencia == "por_vencer");
        if (porVencer > 0)
        {
            dto.Avisos.Add($"{porVencer} contrato(s) vencen en {SituacionDelPersonal.DiasDeAviso} días o menos: decide si se renuevan.");
        }

        return dto;
    }

    public async Task<ContratoDto> GuardarAsync(Guid organizacionId, GuardarContratoDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (string.IsNullOrWhiteSpace(entrada.Titulo))
        {
            throw new UserFriendlyException("Ponle un nombre al contrato (por ejemplo «Renta del local centro»).");
        }

        string? trabajador = null;
        if (entrada.TrabajadorId is { } tid)
        {
            trabajador = (await _trabajadores.FirstOrDefaultAsync(t => t.Id == tid && t.OrganizacionId == organizacionId)
                          ?? throw new EntityNotFoundException(typeof(Trabajador), tid)).NombreCompleto;
        }

        string? documento = null;
        if (entrada.DocumentoId is { } did)
        {
            documento = (await _documentos.FirstOrDefaultAsync(d => d.Id == did && d.OrganizacionId == organizacionId)
                         ?? throw new EntityNotFoundException(typeof(Documento), did)).NombreOriginal;
        }

        Contrato c;
        if (entrada.Id is { } id)
        {
            c = await _contratos.FirstOrDefaultAsync(x => x.Id == id && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Contrato), id);
        }
        else
        {
            c = new Contrato(GuidGenerator.Create(), organizacionId);
        }

        c.Describir(entrada.Titulo, entrada.Contraparte, entrada.Clase, entrada.Rfc, entrada.NombreDeLaContraparte, entrada.TrabajadorId,
            entrada.Inicio, entrada.Fin, entrada.Monto, entrada.Periodicidad, entrada.DocumentoId, entrada.Notas);
        if (entrada.Id is null)
        {
            await _contratos.InsertAsync(c, autoSave: true);
        }
        else
        {
            await _contratos.UpdateAsync(c, autoSave: true);
        }

        return Describir(c, DateOnly.FromDateTime(Clock.Now), trabajador, documento);
    }

    public async Task QuitarAsync(Guid organizacionId, Guid contratoId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var c = await _contratos.FirstOrDefaultAsync(x => x.Id == contratoId && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Contrato), contratoId);
        await _contratos.DeleteAsync(c, autoSave: true);
    }

    private static ContratoDto Describir(Contrato c, DateOnly hoy, string? trabajador, string? documento) => new()
    {
        Id = c.Id, Titulo = c.Titulo, Contraparte = c.Contraparte, Clase = c.Clase, Rfc = c.Rfc, NombreDeLaContraparte = c.NombreDeLaContraparte,
        TrabajadorId = c.TrabajadorId, NombreDelTrabajador = trabajador, Inicio = c.Inicio, Fin = c.Fin, Monto = c.Monto,
        Periodicidad = c.Periodicidad, DocumentoId = c.DocumentoId, NombreDelDocumento = documento, Notas = c.Notas,
        Vigencia = SituacionDelPersonal.Vigencia(c.Fin, hoy),
    };
}
