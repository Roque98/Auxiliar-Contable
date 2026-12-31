using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Documentos;
using AuxiliarContable.MiNegocio;
using AuxiliarContable.Nomina;
using AuxiliarContable.Personal;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.Entes;

[Authorize]
public class EntesAppService : AuxiliarContableAppService, IEntesAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Ente, Guid> _entes;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IAsyncQueryableExecuter _ejecutor;
    private readonly IMiNegocioAppService _miNegocio;
    private readonly IPerfilFiscalAppService _perfiles;
    private readonly IRepository<Trabajador, Guid> _trabajadores;
    private readonly IRepository<Contrato, Guid> _contratos;

    public EntesAppService(Autorizador autorizador, IRepository<Ente, Guid> entes, IRepository<RenglonDeCfdi, Guid> renglones,
        IRepository<Documento, Guid> documentos, IAsyncQueryableExecuter ejecutor, IMiNegocioAppService miNegocio,
        IPerfilFiscalAppService perfiles, IRepository<Trabajador, Guid> trabajadores, IRepository<Contrato, Guid> contratos)
    {
        _trabajadores = trabajadores;
        _contratos = contratos;
        _autorizador = autorizador;
        _entes = entes;
        _renglones = renglones;
        _documentos = documentos;
        _ejecutor = ejecutor;
        _miNegocio = miNegocio;
        _perfiles = perfiles;
    }

    public async Task<EntesDto> GetListAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (anio is < 2000 or > 2100 || mes is < 1 or > 12)
        {
            throw new UserFriendlyException("El periodo no es válido.");
        }

        var proveedores = await _miNegocio.GetProveedoresAsync(organizacionId, anio, mes);
        var clientes = await _miNegocio.GetClientesAsync(organizacionId, anio, mes);
        var renglones = await RenglonesAsync(organizacionId, anio, mes);
        var guardados = await _entes.GetListAsync(e => e.OrganizacionId == organizacionId);

        // La primera factura de alguien nuevo lo da de alta (el usuario no quiere capturarlo a mano)
        var conocidos = guardados.Select(e => e.Rfc).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nuevos = renglones.Where(r => !Ente.EsGenerico(r.Rfc) && r.Rfc.Length is 12 or 13 && !conocidos.Contains(r.Rfc))
            .GroupBy(r => r.Rfc.ToUpperInvariant())
            .Select(g => new Ente(GuidGenerator.Create(), organizacionId, g.Key,
                g.Select(r => r.Nombre).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? g.Key, Ente.DeFactura))
            .ToList();
        if (nuevos.Count > 0)
        {
            await _entes.InsertManyAsync(nuevos, autoSave: true);
            guardados.AddRange(nuevos);
        }

        var dto = new EntesDto
        {
            Anio = anio, Mes = mes, HayContabilidad = proveedores.HayContabilidad || clientes.HayContabilidad,
            Entes = ArmadoDeEntes.Armar(proveedores.Proveedores, clientes.Clientes, renglones, guardados),
            NuevosDeFacturas = nuevos.Count,
        };

        // Liga a Personal y a Contratos (Excel: «afecta a contratos» y a personal desde el ente)
        var personal = (await _trabajadores.GetListAsync(t => t.OrganizacionId == organizacionId && t.Rfc != null))
            .Select(t => t.Rfc!.Trim().ToUpperInvariant()).ToHashSet();
        var contratos = (await _contratos.GetListAsync(c => c.OrganizacionId == organizacionId && c.Rfc != null))
            .GroupBy(c => c.Rfc!.ToUpperInvariant()).ToDictionary(g => g.Key, g => g.Count());
        foreach (var e in dto.Entes)
        {
            e.Contratos = contratos.GetValueOrDefault(e.Rfc.ToUpperInvariant());
            if (personal.Contains(e.Rfc.ToUpperInvariant()))
            {
                e.Papeles.Add("personal");
            }
        }
        if (!dto.HayContabilidad && dto.Entes.Count > 0)
        {
            dto.Avisos.Add("Todavía no hay pólizas: lo comprado y vendido sale de las facturas, y el reparto por cuenta aparece cuando se haga la contabilidad.");
        }

        return dto;
    }

    public async Task<EnteDto> GuardarAsync(Guid organizacionId, GuardarEnteDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var rfc = RfcValido(entrada.Rfc);
        if (string.IsNullOrWhiteSpace(entrada.Nombre))
        {
            throw new UserFriendlyException("Escribe el nombre o la razón social.");
        }

        var ente = await _entes.FirstOrDefaultAsync(e => e.OrganizacionId == organizacionId && e.Rfc == rfc);
        if (ente is null)
        {
            ente = new Ente(GuidGenerator.Create(), organizacionId, rfc, entrada.Nombre, Ente.Manual);
            ente.CambiarDatos(entrada.Nombre, entrada.NombreComercial, entrada.Regimen, entrada.CodigoPostal, entrada.Domicilio,
                entrada.Actividad, entrada.LigaDeFacturacion, entrada.Notas);
            await _entes.InsertAsync(ente, autoSave: true);
        }
        else
        {
            ente.CambiarDatos(entrada.Nombre, entrada.NombreComercial, entrada.Regimen, entrada.CodigoPostal, entrada.Domicilio,
                entrada.Actividad, entrada.LigaDeFacturacion, entrada.Notas);
            await _entes.UpdateAsync(ente, autoSave: true);
        }

        return Datos(ente);
    }

    public async Task<EnteDto> LeerConstanciaAsync(Guid organizacionId, Volo.Abp.Content.IRemoteStreamContent archivo)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (archivo.ContentLength is > ConstanciaDeTercero.MaxBytes)
        {
            throw new UserFriendlyException("La constancia pesa demasiado (máximo 5 MB).");
        }

        await using var flujo = archivo.GetStream();
        using var memoria = new System.IO.MemoryStream();
        await flujo.CopyToAsync(memoria);
        if (memoria.Length > ConstanciaDeTercero.MaxBytes)
        {
            throw new UserFriendlyException("La constancia pesa demasiado (máximo 5 MB).");
        }

        var datos = ConstanciaDeTercero.Leer(memoria.ToArray())
                    ?? throw new UserFriendlyException("No pudimos leer esa constancia. Sube el PDF que da el SAT (no una foto ni un escaneo).");
        var rfc = RfcValido(datos.Rfc);
        var ente = await _entes.FirstOrDefaultAsync(e => e.OrganizacionId == organizacionId && e.Rfc == rfc);
        if (ente is null)
        {
            ente = new Ente(GuidGenerator.Create(), organizacionId, rfc, datos.Nombre, Ente.DeConstancia);
            ente.TomarDeLaConstancia(datos.Nombre, datos.Regimen, datos.CodigoPostal, Clock.Now.ToUniversalTime());
            await _entes.InsertAsync(ente, autoSave: true);
        }
        else
        {
            ente.TomarDeLaConstancia(datos.Nombre, datos.Regimen, datos.CodigoPostal, Clock.Now.ToUniversalTime());
            await _entes.UpdateAsync(ente, autoSave: true);
        }

        return Datos(ente);
    }

    /// <summary>Los renglones de las facturas vigentes de enero al mes, del lado del negocio (compra o venta).</summary>
    private async Task<List<ArmadoDeEntes.Renglon>> RenglonesAsync(Guid organizacionId, int anio, int mes)
    {
        var desde = new DateOnly(anio, 1, 1);
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync()).Where(r => r.OrganizacionId == organizacionId)
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { r.DocumentoId, r.EmisorRfc, r.EmisorNombre, r.ReceptorRfc, r.ReceptorNombre, r.Descripcion, r.Importe, r.Descuento, r.TipoDeCambio };
        var filas = await _ejecutor.ToListAsync(q.Take(100_000));
        if (filas.Count == 0)
        {
            return [];
        }

        var propio = await RfcDelClienteAsync(organizacionId)
                     ?? filas.SelectMany(f => new[] { f.EmisorRfc, f.ReceptorRfc }).GroupBy(x => x).MaxBy(g => g.Count())!.Key;
        return filas.Where(f => f.EmisorRfc == propio ^ f.ReceptorRfc == propio)
            .Select(f => f.ReceptorRfc == propio
                ? new ArmadoDeEntes.Renglon(f.EmisorRfc, f.EmisorNombre, true, f.Descripcion, (f.Importe - f.Descuento) * f.TipoDeCambio, f.DocumentoId.ToString())
                : new ArmadoDeEntes.Renglon(f.ReceptorRfc, f.ReceptorNombre, false, f.Descripcion, (f.Importe - f.Descuento) * f.TipoDeCambio, f.DocumentoId.ToString()))
            .ToList();
    }

    private async Task<string?> RfcDelClienteAsync(Guid organizacionId)
    {
        var perfil = await _perfiles.GetAsync(organizacionId);
        var rfc = perfil.Campos.FirstOrDefault(c => c.Clave == CamposDelPerfil.Rfc)?.Valor?.Trim().ToUpperInvariant();
        return string.IsNullOrWhiteSpace(rfc) ? null : rfc;
    }

    private static string RfcValido(string rfc)
    {
        var r = (rfc ?? "").Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(r, @"^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$"))
        {
            throw new UserFriendlyException("El RFC no es válido (12 caracteres una empresa, 13 una persona).");
        }

        return r;
    }

    private static EnteDto Datos(Ente e) => new()
    {
        Rfc = e.Rfc, Nombre = e.Nombre, NombreComercial = e.NombreComercial, Regimen = e.Regimen, CodigoPostal = e.CodigoPostal,
        Domicilio = e.Domicilio, Actividad = e.Actividad, LigaDeFacturacion = e.LigaDeFacturacion, Notas = e.Notas, Origen = e.Origen,
        TieneConstancia = e.ConstanciaLeidaUtc is not null,
    };
}
