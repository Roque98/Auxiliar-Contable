using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Nomina;

[Authorize]
public class ExpedienteDeNominaAppService : AuxiliarContableAppService, IExpedienteDeNominaAppService
{
    /// <summary>El fundamento de cada materia cuando el cliente la elige a mano.</summary>
    public static readonly Dictionary<string, string> FundamentoDeMateria = new()
    {
        ["lft"] = "LFT 804 (lista de raya, recibos, controles de asistencia y contratos que el patrón conserva)",
        ["lisr"] = "LISR 94, 96 y 99 (sueldos, retención mensual y CFDI de nómina)",
        ["imss"] = "LSS 15 (inscribir, avisar altas y bajas, determinar y pagar cuotas)",
        ["infonavit"] = "LINFONAVIT 29 (aportaciones del 5 % y descuentos por crédito)",
        ["fonacot"] = "LFT 132-XXVI y 110-VII (retener y enterar los abonos al INFONACOT)",
        ["prevision_social"] = "LFT 132, 153-A y 153-V (capacitación, seguridad e higiene); NOM-035-STPS-2018",
    };

    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IRepository<Trabajador, Guid> _trabajadores;
    private readonly IRepository<ClasificacionDeNomina, Guid> _clasificaciones;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;

    public ExpedienteDeNominaAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos, IRepository<Trabajador, Guid> trabajadores,
        IRepository<ClasificacionDeNomina, Guid> clasificaciones, IRepository<RenglonDeCfdi, Guid> renglones)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _trabajadores = trabajadores;
        _clasificaciones = clasificaciones;
        _renglones = renglones;
    }

    public async Task<ExpedienteDeNominaDto> GetExpedienteAsync(Guid organizacionId, int anio)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (anio is < 2000 or > 2100)
        {
            throw new UserFriendlyException("Año no válido.");
        }

        var trabajadores = await _trabajadores.GetListAsync(t => t.OrganizacionId == organizacionId);
        var conocidos = trabajadores.Select(t => new ClasificadorDeNomina.TrabajadorConocido(t.Id, t.NombreCompleto, t.Rfc, t.Curp, t.Nss)).ToList();
        var desde = new DateTime(anio, 1, 1);
        var hasta = desde.AddYears(1);
        var docs = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
            .Where(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Nomina
                        && ((d.FechaDelDocumento ?? d.CreationTime) >= desde) && ((d.FechaDelDocumento ?? d.CreationTime) < hasta))
            .OrderByDescending(d => d.FechaDelDocumento ?? d.CreationTime)
            .Take(1000));
        var ids = docs.Select(d => d.Id).ToList();
        var guardadas = (await _clasificaciones.GetListAsync(c => c.OrganizacionId == organizacionId && ids.Contains(c.DocumentoId)))
            .GroupBy(c => c.DocumentoId).ToDictionary(g => g.Key, g => g.ToList());

        var lista = new List<DocumentoDeNominaDto>();
        foreach (var d in docs)
        {
            var fecha = d.FechaDelDocumento ?? d.CreationTime;
            if (guardadas.TryGetValue(d.Id, out var cs))
            {
                lista.AddRange(cs.Select(c => new DocumentoDeNominaDto
                {
                    DocumentoId = d.Id, Nombre = d.NombreOriginal, Fecha = fecha, TrabajadorId = c.TrabajadorId, Materia = c.Materia,
                    Detalle = c.Detalle, Periodo = c.Periodo, Fundamento = c.Fundamento, Origen = c.Origen, Nota = c.Nota,
                }));
                continue;
            }

            // Sin clasificar: lo que propone el sistema (no se guarda hasta que alguien lo corrige).
            var p = ClasificadorDeNomina.Proponer($"{d.NombreOriginal} {LoLeido(d)}", conocidos);
            var para = p.Trabajadores.Count == 0 ? new List<Guid?> { null } : p.Trabajadores.Select(x => (Guid?)x).ToList();
            lista.AddRange(para.Select(t => new DocumentoDeNominaDto
            {
                DocumentoId = d.Id, Nombre = d.NombreOriginal, Fecha = fecha, TrabajadorId = t, Materia = p.Materia, Detalle = p.Detalle,
                Periodo = fecha.ToString("yyyy-MM"), Fundamento = string.IsNullOrEmpty(p.Fundamento) ? null : p.Fundamento, Origen = "sistema",
            }));
        }

        lista.AddRange(await RecibosTimbradosAsync(organizacionId, anio, trabajadores));
        return new ExpedienteDeNominaDto
        {
            Anio = anio,
            Trabajadores = trabajadores.OrderBy(t => t.FechaBaja != null).ThenBy(t => t.NombreCompleto, StringComparer.CurrentCultureIgnoreCase)
                .Select(t => new TrabajadorDelExpedienteDto { Id = t.Id, Nombre = t.NombreCompleto, Rfc = t.Rfc, Puesto = t.Puesto, Activo = t.FechaBaja == null })
                .ToList(),
            Documentos = lista.OrderByDescending(x => x.Fecha).ToList(),
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
        };
    }

    public async Task<ExpedienteDeNominaDto> ClasificarAsync(Guid organizacionId, Guid documentoId, ClasificarDocumentoDeNominaDto input)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var d = await _documentos.FindAsync(documentoId);
        if (d == null || d.OrganizacionId != organizacionId)
        {
            throw new EntityNotFoundException(typeof(Documento), documentoId);
        }

        if (d.Tipo != TipoDeDocumento.Nomina)
        {
            throw new UserFriendlyException("Ese archivo no es de nómina.");
        }

        var ids = input.Trabajadores.Distinct().ToList();
        if (ids.Count > 0 && await _trabajadores.CountAsync(t => t.OrganizacionId == organizacionId && ids.Contains(t.Id)) != ids.Count)
        {
            throw new UserFriendlyException("Alguno de esos trabajadores no es de este cliente.");
        }

        await _clasificaciones.DeleteAsync(c => c.OrganizacionId == organizacionId && c.DocumentoId == documentoId, autoSave: true);
        var fundamento = FundamentoDeMateria.GetValueOrDefault(input.Materia);
        var para = ids.Count == 0 ? new List<Guid?> { null } : ids.Select(x => (Guid?)x).ToList();
        foreach (var t in para)
        {
            await _clasificaciones.InsertAsync(new ClasificacionDeNomina(GuidGenerator.Create(), organizacionId, documentoId, t, input.Materia,
                input.Detalle, input.Periodo, fundamento, "usuario", input.Nota), autoSave: true);
        }

        return await GetExpedienteAsync(organizacionId, (d.FechaDelDocumento ?? d.CreationTime).Year);
    }

    /// <summary>Los CFDI de nómina (tipo N) del año, cada uno con el trabajador de su RFC receptor.</summary>
    private async Task<List<DocumentoDeNominaDto>> RecibosTimbradosAsync(Guid organizacionId, int anio, List<Trabajador> trabajadores)
    {
        var porRfc = trabajadores.Where(t => !string.IsNullOrWhiteSpace(t.Rfc))
            .GroupBy(t => t.Rfc!.Trim().ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First().Id);
        if (porRfc.Count == 0)
        {
            return [];
        }

        var desde = new DateOnly(anio, 1, 1);
        var hasta = desde.AddYears(1);
        var rfcs = porRfc.Keys.ToList();
        var renglones = await AsyncExecuter.ToListAsync((await _renglones.GetQueryableAsync())
            .Where(r => r.OrganizacionId == organizacionId && r.TipoDeComprobante == "N" && r.Fecha >= desde && r.Fecha < hasta
                        && rfcs.Contains(r.ReceptorRfc)));
        return renglones.GroupBy(r => r.DocumentoId).Select(g =>
        {
            var r = g.First();
            return new DocumentoDeNominaDto
            {
                DocumentoId = g.Key, Nombre = $"Recibo timbrado {r.Uuid ?? ""}".Trim(), Fecha = r.Fecha.ToDateTime(TimeOnly.MinValue),
                TrabajadorId = porRfc[r.ReceptorRfc.ToUpperInvariant()], Materia = "lisr", Detalle = "Recibo de nómina timbrado (CFDI)",
                Periodo = r.Fecha.ToString("yyyy-MM"), Fundamento = "LISR 99-III (CFDI de nómina); LISR 94 y 96 (sueldos y retención)",
                Origen = "cfdi", Importe = g.Sum(x => x.Importe - x.Descuento),
            };
        }).ToList();
    }

    private static string LoLeido(Documento d)
    {
        if (d.Analisis == null)
        {
            return "";
        }

        try
        {
            var a = JsonSerializer.Deserialize<AnalisisDeDocumento>(d.Analisis);
            return $"{a?.Tipo} {a?.QueEs} {a?.Explicacion}";
        }
        catch (JsonException)
        {
            return "";
        }
    }
}
