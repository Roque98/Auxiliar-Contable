using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Carpeta;

/// <summary>Ver <see cref="ICarpetaAppService"/>.</summary>
[Authorize]
public class CarpetaAppService : AuxiliarContableAppService, ICarpetaAppService
{
    /// <summary>Para no tumbar el servidor con un mes enorme: lo que pasa de aquí se baja de la bóveda.</summary>
    public const long MaxBytes = 200L * 1024 * 1024;

    private readonly Autorizador _autorizador;
    private readonly IOperacionesAppService _operaciones;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IRepository<Organizacion, Guid> _organizaciones;
    private readonly AlmacenDeDocumentos _almacen;

    public CarpetaAppService(Autorizador autorizador, IOperacionesAppService operaciones, IRepository<Documento, Guid> documentos,
        IRepository<Organizacion, Guid> organizaciones, AlmacenDeDocumentos almacen)
    {
        _autorizador = autorizador;
        _operaciones = operaciones;
        _documentos = documentos;
        _organizaciones = organizaciones;
        _almacen = almacen;
    }

    public async Task<CarpetaDelMesDto> GetAsync(Guid organizacionId, int anio, int mes)
    {
        var (ops, estados, docs) = await DelMesAsync(organizacionId, anio, mes);
        var ingresos = ops.Where(o => o.Sentido == SentidoDeOperacion.Entrada).ToList();
        var egresos = ops.Where(o => o.Sentido == SentidoDeOperacion.Salida).ToList();
        return new CarpetaDelMesDto
        {
            Cliente = (await _organizaciones.GetAsync(organizacionId)).Nombre,
            Anio = anio,
            Mes = mes,
            EstadosDeCuenta = estados.Count,
            Ingresos = ingresos.Count,
            TotalIngresos = ingresos.Sum(o => o.Importe ?? 0),
            Egresos = egresos.Count,
            TotalEgresos = egresos.Sum(o => o.Importe ?? 0),
            Pendientes = ops.Count(o => o.Factura.Estado == EstadoDePata.Pendiente || o.Transaccion.Estado == EstadoDePata.Pendiente
                                        || o.ControlInterno.Estado == EstadoDePata.Pendiente),
            Documentos = docs.Count,
        };
    }

    public async Task<IRemoteStreamContent> GetPdfAsync(Guid organizacionId, int anio, int mes)
    {
        var (ops, estados, docs) = await DelMesAsync(organizacionId, anio, mes);
        if (docs.Values.Sum(d => d.Tamano) > MaxBytes)
        {
            throw new UserFriendlyException("Este mes tiene demasiados archivos para una sola carpeta. Bájalos desde la bóveda.");
        }

        // Cada documento se lee una vez: si la factura y el ticket son el mismo archivo, es el mismo objeto (no se repite).
        var leidos = new Dictionary<Guid, ArchivoDeLaCarpeta?>();
        async Task<ArchivoDeLaCarpeta?> Leer(Guid? id)
        {
            if (id is not { } x || !docs.TryGetValue(x, out var d))
            {
                return null;
            }

            if (!leidos.TryGetValue(x, out var a))
            {
                try
                {
                    a = new ArchivoDeLaCarpeta(d.NombreOriginal, d.TipoMime, await _almacen.LeerAsync(d));
                }
                catch (AbpException)
                {
                    a = null;
                }

                leidos[x] = a;
            }

            return a;
        }

        var listaDeEstados = new List<ArchivoDeLaCarpeta>();
        foreach (var e in estados)
        {
            if (await Leer(e.Id) is { } a)
            {
                listaDeEstados.Add(a);
            }
        }

        var operaciones = new List<OperacionDeLaCarpeta>();
        foreach (var o in ops)
        {
            // La factura: si el XML tiene su PDF en la bóveda (mismo folio fiscal), va el PDF, que es la representación impresa.
            var facturaId = o.Factura.DocumentoId;
            if (facturaId is { } fid && docs.TryGetValue(fid, out var fx) && fx.Uuid is { } uuid
                && docs.Values.FirstOrDefault(d => d.Id != fid && d.Uuid == uuid && d.TipoMime.Contains("pdf", StringComparison.OrdinalIgnoreCase)) is { } pdf)
            {
                facturaId = pdf.Id;
            }

            var enEstado = o.Transaccion.DelBanco
                           || (o.Transaccion.DocumentoId is { } tid && docs.TryGetValue(tid, out var td) && td.Tipo == TipoDeDocumento.EstadoDeCuenta);
            var transaccion = o.Transaccion.DocumentoId is { } t && docs.TryGetValue(t, out var tdoc) && tdoc.Tipo == TipoDeDocumento.EstadoDeCuenta
                ? null
                : await Leer(o.Transaccion.DocumentoId);
            operaciones.Add(new OperacionDeLaCarpeta(o.Fecha, o.Sentido, o.Importe, o.Descripcion, o.Contraparte,
                o.Factura.Estado, o.Factura.Referencia, o.Factura.Motivo, await Leer(facturaId),
                o.Transaccion.Estado, o.Transaccion.Forma, o.Transaccion.Referencia, o.Transaccion.DelBanco ? "conciliado con el estado de cuenta" : null,
                o.Transaccion.Motivo, transaccion, enEstado,
                o.ControlInterno.Estado, o.ControlInterno.Motivo, await Leer(o.ControlInterno.DocumentoId)));
        }

        var cliente = (await _organizaciones.GetAsync(organizacionId)).Nombre;
        var bytes = ArmadorDeCarpeta.Pdf(new DatosDeLaCarpeta(cliente, anio, mes, Clock.Now, listaDeEstados, operaciones));
        return new RemoteStreamContent(new MemoryStream(bytes), $"Carpeta {cliente} {anio}-{mes:00}.pdf", "application/pdf");
    }

    /// <summary>Las operaciones del mes (exige Ver: lo ajeno no existe), sus estados de cuenta y los documentos que tocan.</summary>
    private async Task<(List<OperacionDelClienteDto> Ops, List<Documento> Estados, Dictionary<Guid, Documento> Docs)> DelMesAsync(Guid organizacionId, int anio, int mes)
    {
        var ops = (await _operaciones.GetListAsync(organizacionId, anio, mes)).Operaciones;
        var desde = new DateTime(anio, mes, 1);
        var hasta = desde.AddMonths(1);
        var estados = (await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.EstadoDeCuenta
                                                           && (d.FechaDelDocumento ?? d.CreationTime) >= desde && (d.FechaDelDocumento ?? d.CreationTime) < hasta))
            .OrderBy(d => d.NombreOriginal).ToList();

        var ids = ops.SelectMany(o => new[] { o.Factura.DocumentoId, o.Transaccion.DocumentoId, o.ControlInterno.DocumentoId })
            .Where(x => x != null).Select(x => x!.Value).Distinct().ToList();
        var docs = (await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && ids.Contains(d.Id))).ToDictionary(d => d.Id);
        foreach (var e in estados)
        {
            docs[e.Id] = e;
        }

        // El PDF de cada factura que solo se amarró por su XML.
        var uuids = docs.Values.Where(d => d.Uuid != null).Select(d => d.Uuid!).Distinct().ToList();
        if (uuids.Count > 0)
        {
            foreach (var d in await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Uuid != null && uuids.Contains(d.Uuid)))
            {
                docs.TryAdd(d.Id, d);
            }
        }

        return (ops, estados, docs);
    }
}
