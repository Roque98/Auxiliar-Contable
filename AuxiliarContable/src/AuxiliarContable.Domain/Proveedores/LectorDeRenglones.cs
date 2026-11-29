using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Documentos;
using Microsoft.Extensions.Logging;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Guids;
using Volo.Abp.Linq;

namespace AuxiliarContable.Proveedores;

/// <summary>
/// Pasa los conceptos de los CFDI que aún no se han leído a <see cref="RenglonDeCfdi"/>: una vez por documento (queda
/// marcado aunque no traiga conceptos, como un complemento de pago). Lo corre el vigilante cada pocos minutos y, antes
/// de comparar precios, «Mi negocio» para el cliente que se consulta.
/// </summary>
public class LectorDeRenglones : DomainService
{
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly IAsyncQueryableExecuter _ejecutor;

    public LectorDeRenglones(IRepository<Documento, Guid> documentos, IRepository<RenglonDeCfdi, Guid> renglones, AlmacenDeDocumentos almacen,
        IAsyncQueryableExecuter ejecutor)
    {
        _documentos = documentos;
        _renglones = renglones;
        _almacen = almacen;
        _ejecutor = ejecutor;
    }

    /// <summary>Lee hasta <paramref name="max"/> CFDI pendientes (de un cliente o de todos). Devuelve cuántos leyó.</summary>
    public async Task<int> LeerPendientesAsync(Guid? organizacionId, int max)
    {
        var q = (await _documentos.GetQueryableAsync())
            .Where(d => d.Tipo == TipoDeDocumento.Cfdi && d.RenglonesLeidosUtc == null && !d.XmlDanado);
        if (organizacionId is { } org)
        {
            q = q.Where(d => d.OrganizacionId == org);
        }

        var pendientes = await _ejecutor.ToListAsync(q.OrderBy(d => d.CreationTime).Take(max));
        foreach (var d in pendientes)
        {
            byte[] xml;
            try
            {
                xml = await _almacen.LeerAsync(d);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Logger.LogWarning("No se pudo leer el XML del documento {Id} para sus renglones: {Mensaje}", d.Id, ex.Message);
                d.MarcarRenglonesLeidos(Clock.Now.ToUniversalTime());
                await _documentos.UpdateAsync(d, autoSave: true);
                continue;
            }

            if (RenglonesDelCfdi.Leer(xml) is { } cfdi)
            {
                var renglones = cfdi.Conceptos.Where(c => c.Cantidad > 0)
                    .Select(c => new RenglonDeCfdi(GuidGenerator.Create(), d.OrganizacionId, d.Id, cfdi.Cabecera, c)).ToList();
                if (renglones.Count > 0)
                {
                    await _renglones.InsertManyAsync(renglones, autoSave: true);
                }
            }

            d.MarcarRenglonesLeidos(Clock.Now.ToUniversalTime());
            await _documentos.UpdateAsync(d, autoSave: true);
        }

        return pendientes.Count;
    }
}
