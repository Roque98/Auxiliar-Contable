using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Proveedores;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Encuentra en las facturas del cliente de quién habla cuando cuenta de un proveedor, cliente, acreedor…: por el RFC si
/// lo dio y, si no, por el nombre aunque no sea exacto («Alcatraces» es «LOS ALCATRACES SA DE CV»). De un proveedor se
/// busca entre quienes le facturan (emisores); de un cliente, entre a quienes factura (receptores).
/// </summary>
public class IdentificadorDeTerceros : ITransientDependency
{
    /// <summary>Temas cuyo tercero le factura al cliente.</summary>
    public static readonly IReadOnlySet<string> LeFacturan = new HashSet<string>(StringComparer.Ordinal)
    {
        "proveedores", "acreedores", "anticipos_a_proveedores", "prestamos", "arrendamiento_financiero", "rentas", "honorarios",
        "fletes", "mantenimiento",
    };

    /// <summary>Temas cuyo tercero recibe las facturas del cliente.</summary>
    public static readonly IReadOnlySet<string> LesFactura = new HashSet<string>(StringComparer.Ordinal)
    {
        "clientes", "deudores", "anticipos_de_clientes",
    };

    public static string? LadoDe(string tema) => LeFacturan.Contains(tema) ? "emisor" : LesFactura.Contains(tema) ? "receptor" : null;

    public sealed record Tercero(string Rfc, string Nombre, int Facturas, decimal Total);

    public sealed record Resultado(Tercero? Identificado, double Parecido, List<(Tercero Tercero, double Parecido)> Candidatos);

    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly IAsyncQueryableExecuter _ejecutor;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;

    public IdentificadorDeTerceros(IRepository<RenglonDeCfdi, Guid> renglones, IAsyncQueryableExecuter ejecutor, IRepository<PerfilFiscal, Guid> perfiles)
    {
        _renglones = renglones;
        _ejecutor = ejecutor;
        _perfiles = perfiles;
    }

    /// <summary>Para cada cosa con lado (proveedor, cliente…), de quién se trata. Las demás no van.</summary>
    public async Task<Dictionary<Guid, Resultado>> IdentificarAsync(Guid organizacionId, IReadOnlyList<LoQueCuenta> cosas)
    {
        var conLado = cosas.Where(c => LadoDe(c.Tema) != null).ToList();
        if (conLado.Count == 0)
        {
            return [];
        }

        var (emisores, receptores) = await TercerosAsync(organizacionId);
        var r = new Dictionary<Guid, Resultado>();
        foreach (var c in conLado)
        {
            var lista = LadoDe(c.Tema) == "emisor" ? emisores : receptores;
            if (c.Rfc is { Length: > 0 } rfc)
            {
                var t = lista.FirstOrDefault(x => x.Rfc == rfc) ?? (emisores.Concat(receptores).FirstOrDefault(x => x.Rfc == rfc));
                r[c.Id] = new Resultado(t, t is null ? 0 : 1, []);
                continue;
            }

            var candidatos = ParecidoDeNombres.Buscar(c.Titulo, lista.Select(t => (t.Rfc, t.Nombre)));
            var porRfc = lista.ToDictionary(t => t.Rfc);
            var conDatos = candidatos.Select(x => (porRfc[x.Rfc], x.Parecido)).ToList();
            r[c.Id] = ParecidoDeNombres.EsSeguro(candidatos)
                ? new Resultado(conDatos[0].Item1, conDatos[0].Parecido, [])
                : new Resultado(null, 0, conDatos);
        }

        return r;
    }

    /// <summary>Quién le factura al cliente y a quién factura, con cuántas facturas y cuánto (tipo I, en pesos).</summary>
    private async Task<(List<Tercero> Emisores, List<Tercero> Receptores)> TercerosAsync(Guid organizacionId)
    {
        var q = (await _renglones.GetQueryableAsync()).Where(x => x.OrganizacionId == organizacionId);
        var filas = await _ejecutor.ToListAsync(q
            .GroupBy(x => new { x.DocumentoId, x.EmisorRfc, x.EmisorNombre, x.ReceptorRfc, x.ReceptorNombre, x.TipoDeComprobante, x.TipoDeCambio })
            .Select(g => new { g.Key.EmisorRfc, g.Key.EmisorNombre, g.Key.ReceptorRfc, g.Key.ReceptorNombre, g.Key.TipoDeComprobante, g.Key.TipoDeCambio,
                Importe = g.Sum(x => x.Importe - x.Descuento) }));
        if (filas.Count == 0)
        {
            return ([], []);
        }

        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        var rfcCliente = perfil?.Dato(CamposDelPerfil.Rfc)?.Valor?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(rfcCliente))
        {
            // Sin perfil: el RFC que más aparece en sus facturas es el suyo
            rfcCliente = filas.Select(f => f.EmisorRfc).Concat(filas.Select(f => f.ReceptorRfc)).GroupBy(x => x).MaxBy(g => g.Count())?.Key ?? "";
        }

        List<Tercero> Lado(bool emisor) => filas
            .Where(f => emisor ? f.ReceptorRfc == rfcCliente && f.EmisorRfc != rfcCliente : f.EmisorRfc == rfcCliente && f.ReceptorRfc != rfcCliente)
            .GroupBy(f => emisor ? f.EmisorRfc : f.ReceptorRfc)
            .Select(g => new Tercero(g.Key,
                g.GroupBy(f => emisor ? f.EmisorNombre : f.ReceptorNombre).Where(n => n.Key.Length > 0).MaxBy(n => n.Count())?.Key ?? g.Key,
                g.Count(),
                Math.Round(g.Where(f => f.TipoDeComprobante == "I").Sum(f => f.Importe * (f.TipoDeCambio == 0 ? 1 : f.TipoDeCambio)), 2)))
            .ToList();
        return (Lado(true), Lado(false));
    }
}
