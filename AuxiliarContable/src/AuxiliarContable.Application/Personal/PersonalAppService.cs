using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Nomina;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Personal;

[Authorize]
public class PersonalAppService : AuxiliarContableAppService, IPersonalAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Trabajador, Guid> _trabajadores;
    private readonly IRepository<Candidato, Guid> _candidatos;
    private readonly IRepository<Contrato, Guid> _contratos;

    public PersonalAppService(Autorizador autorizador, IRepository<Trabajador, Guid> trabajadores, IRepository<Candidato, Guid> candidatos,
        IRepository<Contrato, Guid> contratos)
    {
        _autorizador = autorizador;
        _trabajadores = trabajadores;
        _candidatos = candidatos;
        _contratos = contratos;
    }

    public async Task<PersonalDto> GetAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var hoy = DateOnly.FromDateTime(Clock.Now);
        var contratos = (await _contratos.GetListAsync(c => c.OrganizacionId == organizacionId && c.TrabajadorId != null))
            .GroupBy(c => c.TrabajadorId!.Value).ToDictionary(g => g.Key, g => g.Count());
        var personas = (await _trabajadores.GetListAsync(t => t.OrganizacionId == organizacionId))
            .Select(t => DeTrabajador(t, hoy, contratos.GetValueOrDefault(t.Id)))
            .Concat((await _candidatos.GetListAsync(c => c.OrganizacionId == organizacionId)).Select(c => DeCandidato(c, hoy)))
            .OrderBy(p => p.Situacion == "baja")
            .ThenBy(p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var dto = new PersonalDto
        {
            Personas = personas,
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
        };
        foreach (var p in personas.Where(p => p.Situacion != "baja" && p.DiasParaQueTermine is >= 0 and <= SituacionDelPersonal.DiasDeAviso))
        {
            var que = p.Situacion == "a_prueba" ? "su periodo de prueba" : p.Situacion == "capacitacion" ? "su capacitación inicial" : "su contrato";
            dto.Avisos.Add($"A {p.Nombre} se le termina {que} en {p.DiasParaQueTermine} día(s): decide si sigue (si sigue trabajando sin aviso, la relación se vuelve por tiempo indefinido, LFT 39-D y 39-F).");
        }

        return dto;
    }

    public async Task<PersonaDto> GuardarDatosLaboralesAsync(Guid organizacionId, Guid trabajadorId, DatosLaboralesDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var t = await _trabajadores.FirstOrDefaultAsync(x => x.Id == trabajadorId && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Trabajador), trabajadorId);
        if (entrada.TipoDeContrato is not null and not "indefinido" && entrada.FinDelContrato is null && entrada.TipoDeContrato != "obra_determinada")
        {
            throw new UserFriendlyException("Pon cuándo termina la prueba, la capacitación o el contrato.");
        }

        t.DatosLaborales(entrada.Puesto, entrada.AreaDeTrabajo, entrada.TipoDeContrato, entrada.FinDelContrato, entrada.Domicilio);
        await _trabajadores.UpdateAsync(t, autoSave: true);
        return DeTrabajador(t, DateOnly.FromDateTime(Clock.Now), 0);
    }

    public async Task<PersonaDto> GuardarCandidatoAsync(Guid organizacionId, GuardarCandidatoDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (string.IsNullOrWhiteSpace(entrada.Nombre))
        {
            throw new UserFriendlyException("Escribe el nombre.");
        }

        if (!string.IsNullOrWhiteSpace(entrada.Curp) && LectorDeCurp.Leer(entrada.Curp) is null)
        {
            throw new UserFriendlyException("La CURP no tiene la forma correcta (18 caracteres).");
        }

        Candidato c;
        if (entrada.Id is { } id)
        {
            c = await _candidatos.FirstOrDefaultAsync(x => x.Id == id && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Candidato), id);
            c.Describir(entrada.Nombre, entrada.Curp, entrada.Rfc, entrada.Puesto, entrada.AreaDeTrabajo, entrada.Telefono, entrada.Domicilio, entrada.Notas);
            await _candidatos.UpdateAsync(c, autoSave: true);
        }
        else
        {
            c = new Candidato(GuidGenerator.Create(), organizacionId);
            c.Describir(entrada.Nombre, entrada.Curp, entrada.Rfc, entrada.Puesto, entrada.AreaDeTrabajo, entrada.Telefono, entrada.Domicilio, entrada.Notas);
            await _candidatos.InsertAsync(c, autoSave: true);
        }

        return DeCandidato(c, DateOnly.FromDateTime(Clock.Now));
    }

    public async Task QuitarCandidatoAsync(Guid organizacionId, Guid candidatoId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var c = await _candidatos.FirstOrDefaultAsync(x => x.Id == candidatoId && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(Candidato), candidatoId);
        await _candidatos.DeleteAsync(c, autoSave: true);
    }

    private static PersonaDto DeTrabajador(Trabajador t, DateOnly hoy, int contratos)
    {
        var p = new PersonaDto
        {
            Id = t.Id, Tipo = "trabajador", Nombre = t.NombreCompleto, Curp = t.Curp, Rfc = t.Rfc, Nss = t.Nss, Puesto = t.Puesto,
            Area = t.Area, Domicilio = t.Domicilio, TipoDeContrato = t.TipoDeContrato, FinDelContrato = t.FinDelContrato,
            FechaIngreso = t.FechaIngreso, FechaBaja = t.FechaBaja,
            Situacion = SituacionDelPersonal.DeTrabajador(t.FechaBaja, t.TipoDeContrato, hoy),
            DiasParaQueTermine = SituacionDelPersonal.DiasPara(t.FinDelContrato, hoy),
            Contratos = contratos,
        };
        return ConCurp(p, hoy);
    }

    private static PersonaDto DeCandidato(Candidato c, DateOnly hoy) => ConCurp(new PersonaDto
    {
        Id = c.Id, Tipo = "candidato", Nombre = c.Nombre, Curp = c.Curp, Rfc = c.Rfc, Puesto = c.Puesto, Area = c.Area,
        Telefono = c.Telefono, Domicilio = c.Domicilio, Notas = c.Notas, Situacion = "por_contratar",
    }, hoy);

    private static PersonaDto ConCurp(PersonaDto p, DateOnly hoy)
    {
        if (LectorDeCurp.Leer(p.Curp) is { } d)
        {
            p.Nacimiento = d.Nacimiento;
            p.Edad = LectorDeCurp.Edad(d.Nacimiento, hoy);
            p.Sexo = d.Sexo;
            p.EntidadDeNacimiento = d.Entidad;
        }

        return p;
    }
}
