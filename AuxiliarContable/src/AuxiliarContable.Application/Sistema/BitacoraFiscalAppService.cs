using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Content;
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
    private readonly IRepository<PolizasDelMes, Guid> _polizas;

    public BitacoraFiscalAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos, AlmacenDeDocumentos almacen,
        RegistroDeOperaciones registro, IRepository<PolizasDelMes, Guid> polizas)
    {
        _polizas = polizas;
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

        // Sus PDF (representación impresa) se suben aparte con el mismo UUID.
        var uuids = resultado.Facturas.Where(f => f.Uuid != null).Select(f => f.Uuid!).ToList();
        if (uuids.Count > 0)
        {
            var pdfs = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(d => d.OrganizacionId == organizacionId && d.Uuid != null && uuids.Contains(d.Uuid) && d.TipoMime.Contains("pdf"))
                .Select(d => new { d.Id, d.Uuid }));
            var porUuid = pdfs.GroupBy(x => x.Uuid!).ToDictionary(g => g.Key, g => g.First().Id);
            foreach (var f in resultado.Facturas)
            {
                if (f.Uuid != null && porUuid.TryGetValue(f.Uuid, out var pdf))
                {
                    f.PdfId = pdf;
                }
            }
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

    public async Task<BitacoraContableDto> GetPolizasAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new AbpAuthorizationException("Las pólizas son del despacho.");
        }

        if (anio is < 2000 or > 2100 || mes is < 0 or > 12)
        {
            throw new UserFriendlyException("Periodo no válido.");
        }

        var meses = await _polizas.GetListAsync(p => p.OrganizacionId == organizacionId && p.Anio == anio && (mes == 0 || p.Mes == mes));
        var resultado = new BitacoraContableDto { Anio = anio, Mes = mes };
        IEnumerable<int> periodo = mes == 0 ? Enumerable.Range(1, 12) : [mes];
        resultado.MesesSinPolizas = periodo.Where(m => meses.All(p => p.Mes != m)).ToList();
        foreach (var p in meses.OrderBy(x => x.Mes))
        {
            resultado.Renglones.AddRange(Renglones(p.Mes, p.Resultado));
        }

        return resultado;
    }

    public async Task<ComplementosDelMesDto> GetComplementosAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        return (await ComplementosAsync(organizacionId, anio, mes)).Dto;
    }

    public async Task<IRemoteStreamContent> GetComplementosZipAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var (dto, docs) = await ComplementosAsync(organizacionId, anio, mes);
        if (dto.Complementos.Count == 0)
        {
            throw new UserFriendlyException("No hay complementos de pago en ese mes.");
        }

        var salida = new MemoryStream();
        using (var zip = new ZipArchive(salida, ZipArchiveMode.Create, leaveOpen: true))
        {
            async Task Poner(Guid? id, string ruta)
            {
                if (id is { } i && docs.TryGetValue(i, out var d))
                {
                    var bytes = await _almacen.LeerAsync(d);
                    var e = zip.CreateEntry(ruta, CompressionLevel.Optimal);
                    await using var s = e.Open();
                    await s.WriteAsync(bytes);
                }
            }

            foreach (var c in dto.Complementos)
            {
                var carpeta = Limpio($"{c.Fecha:yyyy-MM-dd} {(c.Sentido == "emitido" ? "cobro" : "pago")} {c.ContraparteNombre ?? c.ContraparteRfc} {c.Uuid?[..Math.Min(8, c.Uuid.Length)]}");
                await Poner(c.DocumentoId, $"{carpeta}/complemento.xml");
                await Poner(c.PdfId, $"{carpeta}/complemento.pdf");
                foreach (var f in c.Pagos.SelectMany(p => p.Facturas).GroupBy(f => f.Uuid).Select(g => g.First()))
                {
                    var nombre = Limpio(f.SerieFolio ?? f.Uuid[..Math.Min(8, f.Uuid.Length)]);
                    await Poner(f.DocumentoId, $"{carpeta}/factura {nombre}.xml");
                    await Poner(f.PdfId, $"{carpeta}/factura {nombre}.pdf");
                }
            }
        }

        salida.Position = 0;
        return new RemoteStreamContent(salida, $"Complementos de pago {anio}-{mes:00}.zip", "application/zip");
    }

    private static string Limpio(string s)
    {
        var malos = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':']).ToHashSet();
        var r = new string(s.Select(ch => malos.Contains(ch) ? '_' : ch).ToArray()).Trim();
        return r.Length > 80 ? r[..80] : r;
    }

    /// <summary>Los complementos (CFDI tipo P) con fecha del mes y, por UUID, el XML y el PDF de las facturas que pagan.</summary>
    private async Task<(ComplementosDelMesDto Dto, Dictionary<Guid, Documento> Docs)> ComplementosAsync(Guid organizacionId, int anio, int mes)
    {
        if (anio is < 2000 or > 2100 || mes is < 1 or > 12)
        {
            throw new UserFriendlyException("Periodo no válido.");
        }

        var desde = new DateTime(anio, mes, 1);
        var hasta = desde.AddMonths(1);
        var candidatos = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
            .Where(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Cfdi && !d.TipoMime.Contains("pdf")
                        && (d.FechaDelDocumento ?? d.CreationTime) >= desde && (d.FechaDelDocumento ?? d.CreationTime) < hasta)
            .OrderBy(d => d.FechaDelDocumento ?? d.CreationTime)
            .Take(Tope + 1));
        var rfc = await _registro.RfcAsync(organizacionId);
        var dto = new ComplementosDelMesDto { Anio = anio, Mes = mes, Recortada = candidatos.Count > Tope };
        var docs = new Dictionary<Guid, Documento>();
        var vistos = new HashSet<string>();
        foreach (var d in candidatos.Take(Tope))
        {
            byte[] xml;
            try
            {
                xml = await _almacen.LeerAsync(d);
            }
            catch (AbpException)
            {
                continue;
            }

            var h = HuellaFiscal.Leer(xml);
            if (h is null || h.Tipo != "P" || (h.Uuid is { } u && !vistos.Add(u)))
            {
                continue;
            }

            var emitido = rfc is not null && h.EmisorRfc == rfc;
            docs[d.Id] = d;
            dto.Complementos.Add(new ComplementoDto
            {
                DocumentoId = d.Id, Uuid = h.Uuid, Fecha = h.Fecha, Sentido = emitido ? "emitido" : "recibido",
                ContraparteRfc = emitido ? h.ReceptorRfc : h.EmisorRfc, ContraparteNombre = emitido ? h.ReceptorNombre : h.EmisorNombre,
                Pagos = ComplementoDePago.Leer(xml).Select(p => new PagoDelComplementoDto
                {
                    Fecha = p.Fecha, Forma = p.Forma, Moneda = p.Moneda, Monto = p.Monto,
                    Facturas = p.Documentos.Select(x => new FacturaPagadaDto
                    {
                        Uuid = x.Uuid, SerieFolio = x.SerieFolio, Parcialidad = x.Parcialidad, SaldoAnterior = x.SaldoAnterior,
                        Pagado = x.Pagado, SaldoInsoluto = x.SaldoInsoluto,
                    }).ToList(),
                }).ToList(),
            });
        }

        // Los XML y PDF de los complementos y de las facturas que pagan (mismo UUID).
        var uuids = dto.Complementos.Select(c => c.Uuid).OfType<string>()
            .Concat(dto.Complementos.SelectMany(c => c.Pagos).SelectMany(p => p.Facturas).Select(f => f.Uuid))
            .Where(u => u.Length > 0).Distinct().ToList();
        if (uuids.Count > 0)
        {
            var relacionados = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(d => d.OrganizacionId == organizacionId && d.Uuid != null && uuids.Contains(d.Uuid)));
            Guid? Pdf(string? uuid) => relacionados.FirstOrDefault(d => d.Uuid == uuid && d.TipoMime.Contains("pdf"))?.Id;
            Documento? Xml(string uuid) => relacionados.FirstOrDefault(d => d.Uuid == uuid && d.Tipo == TipoDeDocumento.Cfdi && !d.TipoMime.Contains("pdf"));
            foreach (var d in relacionados)
            {
                docs[d.Id] = d;
            }

            foreach (var c in dto.Complementos)
            {
                c.PdfId = Pdf(c.Uuid);
                foreach (var f in c.Pagos.SelectMany(p => p.Facturas))
                {
                    f.DocumentoId = Xml(f.Uuid)?.Id;
                    f.PdfId = Pdf(f.Uuid);
                }
            }
        }

        return (dto, docs);
    }

    /// <summary>Aplana las pólizas guardadas (JSON de <see cref="ResultadoContable"/>) en un renglón por cargo o abono.</summary>
    public static IEnumerable<RenglonContableDto> Renglones(int mes, string json)
    {
        foreach (var p in Leer(json).Polizas)
        {
            foreach (var m in p.Movimientos)
            {
                yield return new RenglonContableDto
                {
                    Mes = mes, Operacion = p.Operacion, Tipo = p.Tipo, Numero = p.Numero, Fecha = p.Fecha, Concepto = p.Concepto, Uuid = p.Uuid,
                    Categoria = p.Categoria, Rfc = p.Rfc, Forma = p.Forma, Cuenta = m.Cuenta, Nombre = m.Nombre,
                    Debe = m.Debe, Haber = m.Haber, Texto = m.Texto
                };
            }
        }
    }

    private static ResultadoContable Leer(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ResultadoContable>(json) ?? new ResultadoContable();
        }
        catch (JsonException)
        {
            return new ResultadoContable();
        }
    }
}
