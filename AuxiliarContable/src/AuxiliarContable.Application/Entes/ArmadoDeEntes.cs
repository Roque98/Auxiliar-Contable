using System;
using System.Collections.Generic;
using System.Linq;
using AuxiliarContable.MiNegocio;

namespace AuxiliarContable.Entes;

/// <summary>
/// Junta, por RFC, lo que de un mismo ente está repartido: su ficha de proveedor (pólizas), la de cliente, sus facturas y
/// lo guardado de él (constancia, liga, notas). Sin E/S: se prueba solo.
/// </summary>
public static class ArmadoDeEntes
{
    /// <summary>Un renglón de factura ya del lado del negocio: si es compra (el negocio recibe) o venta.</summary>
    public sealed record Renglon(string Rfc, string Nombre, bool EsCompra, string Descripcion, decimal Importe, string Documento);

    public static List<EnteDto> Armar(
        IEnumerable<ProveedorResumenDto> proveedores,
        IEnumerable<ClienteResumenDto> clientes,
        IEnumerable<Renglon> renglones,
        IEnumerable<Ente> guardados)
    {
        var porRfc = new Dictionary<string, EnteDto>(StringComparer.OrdinalIgnoreCase);
        EnteDto De(string rfc, string nombre)
        {
            if (!porRfc.TryGetValue(rfc, out var e))
            {
                e = new EnteDto { Rfc = rfc.ToUpperInvariant(), Nombre = nombre, Origen = Ente.DeFactura };
                porRfc[rfc] = e;
            }

            return e;
        }

        foreach (var p in proveedores.Where(p => !Ente.EsGenerico(p.Rfc)))
        {
            var e = De(p.Rfc, p.Nombre);
            e.ComprasDelAnio = p.ComprasDelAnio;
            e.LeDebes = p.Saldo;
            e.Mezcla = p.Mezcla;
            e.Situacion69B = p.Situacion69B;
            e.Nivel69B = p.Nivel69B;
        }

        foreach (var c in clientes.Where(c => !c.PublicoEnGeneral && !Ente.EsGenerico(c.Rfc)))
        {
            var e = De(c.Rfc, c.Nombre);
            e.VentasDelAnio = c.VentasDelAnio;
            e.TeDebe = c.Saldo;
            e.Gobierno = c.Gobierno;
            e.Situacion69B ??= c.Situacion69B;
            e.Nivel69B ??= c.Nivel69B;
        }

        var hayPolizasDe = porRfc.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var g in renglones.Where(r => !Ente.EsGenerico(r.Rfc)).GroupBy(r => r.Rfc.ToUpperInvariant()))
        {
            var e = De(g.Key, g.First().Nombre);
            e.Facturas = g.Select(r => r.Documento).Distinct().Count();
            e.LoQueSeLeCompra = Principales(g.Where(r => r.EsCompra));
            e.LoQueSeLeVende = Principales(g.Where(r => !r.EsCompra));
            if (!hayPolizasDe.Contains(g.Key))
            {
                // Sin pólizas todavía: lo facturado da una idea (sin IVA, sin cancelar)
                e.ComprasDelAnio = Math.Round(g.Where(r => r.EsCompra).Sum(r => r.Importe), 2);
                e.VentasDelAnio = Math.Round(g.Where(r => !r.EsCompra).Sum(r => r.Importe), 2);
            }
        }

        foreach (var x in guardados)
        {
            var e = De(x.Rfc, x.Nombre);
            e.Nombre = x.Nombre;
            e.NombreComercial = x.NombreComercial;
            e.Regimen = x.Regimen;
            e.CodigoPostal = x.CodigoPostal;
            e.Domicilio = x.Domicilio;
            e.Actividad = x.Actividad;
            e.LigaDeFacturacion = x.LigaDeFacturacion;
            e.Notas = x.Notas;
            e.Origen = x.Origen;
            e.TieneConstancia = x.ConstanciaLeidaUtc is not null;
        }

        foreach (var e in porRfc.Values)
        {
            e.Papeles = Papeles(e);
            if (e.Nivel69B == "grave")
            {
                foreach (var m in e.Mezcla)
                {
                    var t = TratoFiscal.De(m.Tipo, e.Nivel69B);
                    (m.Isr, m.Iva, m.Fundamento) = (t.Isr, t.Iva, t.Fundamento);
                }
            }
        }

        return porRfc.Values
            .OrderByDescending(e => e.ComprasDelAnio + e.VentasDelAnio)
            .ThenByDescending(e => Math.Abs(e.LeDebes) + Math.Abs(e.TeDebe))
            .ThenBy(e => e.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Un ente puede tener varios papeles a la vez (le compras y le vendes).</summary>
    public static List<string> Papeles(EnteDto e)
    {
        var p = new List<string>();
        if (e.ComprasDelAnio != 0 || e.LoQueSeLeCompra.Count > 0)
        {
            p.Add("proveedor");
        }

        if (e.VentasDelAnio != 0 || e.LoQueSeLeVende.Count > 0)
        {
            p.Add("cliente");
        }

        if (e.LeDebes > 0)
        {
            p.Add("le_debes");
        }

        if (e.TeDebe > 0)
        {
            p.Add("te_debe");
        }

        return p;
    }

    /// <summary>Las tres descripciones con más importe (lo más representativo de ese ente).</summary>
    private static List<string> Principales(IEnumerable<Renglon> renglones) =>
        renglones.GroupBy(r => r.Descripcion.Trim(), StringComparer.CurrentCultureIgnoreCase)
            .Where(g => g.Key.Length > 0)
            .OrderByDescending(g => g.Sum(r => r.Importe))
            .Take(3)
            .Select(g => g.Key)
            .ToList();
}
