using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Sistema;

[Authorize]
public class BitacoraFiscalAppService : AuxiliarContableAppService, IBitacoraFiscalAppService
{
    /// <summary>Tope de CFDI por consulta (un año grande se ve por mes).</summary>
    public const int Tope = 1500;

    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly RegistroDeOperaciones _registro;

    public BitacoraFiscalAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos, AlmacenDeDocumentos almacen,
        RegistroDeOperaciones registro)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _almacen = almacen;
        _registro = registro;
    }

    public async Task<BitacoraFiscalDto> GetFacturasAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (anio is < 2000 or > 2100 || mes is < 0 or > 12)
        {
            throw new UserFriendlyException("Periodo no válido.");
        }

        var desde = new DateTime(anio, mes == 0 ? 1 : mes, 1);
        var hasta = mes == 0 ? desde.AddYears(1) : desde.AddMonths(1);
        var docs = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
            .Where(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Cfdi
                        && (d.FechaDelDocumento ?? d.CreationTime) >= desde && (d.FechaDelDocumento ?? d.CreationTime) < hasta)
            .OrderBy(d => d.FechaDelDocumento ?? d.CreationTime)
            .Take(Tope + 1));

        var rfc = await _registro.RfcAsync(organizacionId);
        var resultado = new BitacoraFiscalDto { Anio = anio, Mes = mes, RfcDelCliente = rfc, Recortada = docs.Count > Tope };
        var vistos = new HashSet<string>();
        foreach (var d in docs.Take(Tope))
        {
            HuellaFiscal? h;
            try
            {
                h = HuellaFiscal.Leer(await _almacen.LeerAsync(d));
            }
            catch (AbpException)
            {
                h = null;
            }

            if (h is null)
            {
                resultado.SinLeer++;
                continue;
            }

            if (h.Uuid is { } u && !vistos.Add(u))
            {
                continue;
            }

            resultado.Facturas.Add(ADto(d.Id, h, rfc));
        }

        return resultado;
    }

    public static FacturaFiscalDto ADto(Guid documentoId, HuellaFiscal h, string? rfcDelCliente)
    {
        var emitida = rfcDelCliente is not null && h.EmisorRfc == rfcDelCliente;
        return new FacturaFiscalDto
        {
            DocumentoId = documentoId,
            Uuid = h.Uuid,
            Fecha = h.Fecha,
            Sentido = emitida ? "emitida" : "recibida",
            Tipo = h.Tipo,
            SerieFolio = string.Join("-", new[] { h.Serie, h.Folio }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } sf ? sf : null,
            ContraparteRfc = emitida ? h.ReceptorRfc : h.EmisorRfc,
            ContraparteNombre = emitida ? h.ReceptorNombre : h.EmisorNombre,
            RegimenEmisor = h.RegimenEmisor,
            UsoCfdi = h.UsoCfdi,
            MetodoPago = h.MetodoPago,
            FormaPago = h.FormaPago,
            Moneda = h.Moneda,
            TipoDeCambio = h.TipoDeCambio,
            SubTotal = h.SubTotal,
            Descuento = h.Descuento,
            Total = h.Total,
            Tasas = h.IvaPorTasa.OrderByDescending(x => x.Key).Select(x => new IvaPorTasaDto { Tasa = x.Key, Base = x.Value.Base, Iva = x.Value.Iva }).ToList(),
            BaseExenta = h.BaseExenta,
            BaseNoObjeto = h.BaseNoObjeto,
            IvaRetenido = h.IvaRetenido,
            IsrRetenido = h.IsrRetenido,
            Ieps = h.Ieps,
            Proporcion = h.Proporcion,
            Tratamientos = h.TratamientosDeIva.ToList(),
            PrimerConcepto = h.PrimerConcepto,
            Conceptos = h.Conceptos,
            DocumentosPagados = h.DocumentosPagados,
        };
    }
}
