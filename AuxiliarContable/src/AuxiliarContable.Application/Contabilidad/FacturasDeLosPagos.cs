using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AuxiliarContable.Documentos;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// Un complemento de pago de noviembre puede pagar una factura PPD de septiembre (o del año pasado). Si esa factura no está
/// en la bóveda, el pago no rebaja nada y el impuesto queda pendiente (pedido 30-nov-2026: «¿la va a descargar también?»).
/// Aquí se ve qué facturas pagan los complementos de un periodo y cuáles faltan, por emitidas y recibidas.
/// </summary>
public class FacturasDeLosPagos : ITransientDependency
{
    private static readonly Regex IdDocumento = new(@"IdDocumento\s*=\s*""([0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12})""",
        RegexOptions.CultureInvariant);

    private readonly IRepository<Documento, Guid> _documentos;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly IAsyncQueryableExecuter _consultas;

    public FacturasDeLosPagos(IRepository<Documento, Guid> documentos, AlmacenDeDocumentos almacen, IAsyncQueryableExecuter consultas)
    {
        _documentos = documentos;
        _almacen = almacen;
        _consultas = consultas;
    }

    /// <summary>Lo que falta: los UUID pagados que no están, de qué lado, y desde qué mes hay complementos que los pagan.</summary>
    public sealed record Faltantes(IReadOnlyList<string> Emitidas, IReadOnlyList<string> Recibidas, DateTime? PrimerPago)
    {
        public bool Hay => Emitidas.Count + Recibidas.Count > 0;
    }

    /// <summary>Los UUID de las facturas que paga un complemento (los «DoctoRelacionado»); vacío si no es un pago.</summary>
    public static IReadOnlyList<string> QuePaga(byte[] xml)
    {
        var datos = DatosDelCfdi.Leer(xml);
        if (datos?.Tipo != "P")
        {
            return [];
        }

        return IdDocumento.Matches(Encoding.UTF8.GetString(xml)).Select(m => m.Groups[1].Value.ToUpperInvariant()).Distinct().ToList();
    }

    public async Task<Faltantes> BuscarAsync(Guid organizacionId, string? rfcDelCliente, DateTime desde, DateTime hasta)
    {
        var delPeriodo = await _consultas.ToListAsync((await _documentos.GetQueryableAsync()).Where(d =>
            d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Cfdi && !d.XmlDanado
            && d.FechaDelDocumento >= desde && d.FechaDelDocumento < hasta));
        var emitidas = new HashSet<string>();
        var recibidas = new HashSet<string>();
        DateTime? primero = null;
        foreach (var d in delPeriodo)
        {
            byte[] xml;
            try
            {
                xml = await _almacen.LeerAsync(d);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                continue;   // un archivo que no se lee no detiene lo demás
            }

            var pagadas = QuePaga(xml);
            if (pagadas.Count == 0)
            {
                continue;
            }

            var emitida = rfcDelCliente != null && string.Equals(DatosDelCfdi.Leer(xml)?.EmisorRfc, rfcDelCliente, StringComparison.OrdinalIgnoreCase);
            (emitida ? emitidas : recibidas).UnionWith(pagadas);
            if (d.FechaDelDocumento is { } f && (primero == null || f < primero))
            {
                primero = f;
            }
        }

        if (emitidas.Count + recibidas.Count == 0)
        {
            return new Faltantes([], [], null);
        }

        var todas = emitidas.Concat(recibidas).ToList();
        var variantes = todas.Concat(todas.Select(u => u.ToLowerInvariant())).ToList();
        var yaEstan = (await _consultas.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(d => d.OrganizacionId == organizacionId && d.Uuid != null && variantes.Contains(d.Uuid))
                .Select(d => d.Uuid!)))
            .Select(u => u.ToUpperInvariant()).ToHashSet();
        return new Faltantes(emitidas.Where(u => !yaEstan.Contains(u)).OrderBy(u => u).ToList(),
            recibidas.Where(u => !yaEstan.Contains(u)).OrderBy(u => u).ToList(), primero);
    }
}
