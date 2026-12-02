using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// La memoria del negocio para el asistente: lo que el cliente platicó en «Platícame de tu negocio» y, debajo, lo que
/// contó por tema (proveedores, clientes, bancos, acreedores, lo nuevo con su revisión). Null si no ha contado nada.
/// </summary>
public static class MemoriaDelNegocio
{
    public static async Task<string?> TextoAsync(IRepository<AcercaDelNegocio, Guid> acerca, IRepository<LoQueCuenta, Guid> cosas, Guid organizacionId,
        IdentificadorDeTerceros? identificador = null)
    {
        var texto = (await acerca.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId))?.Texto?.Trim();
        var lista = await cosas.GetListAsync(c => c.OrganizacionId == organizacionId);
        if (lista.Count == 0)
        {
            return string.IsNullOrWhiteSpace(texto) ? null : texto;
        }

        return (string.IsNullOrWhiteSpace(texto) ? "" : texto + "\n\n")
               + "Lo que contó por tema en «Mi negocio» (lo marcado «Revisión» lo clasificó la plataforma):\n"
               + TemasDelNegocio.Memoria(lista, enFacturas: identificador is null ? null : (await identificador.IdentificarAsync(organizacionId, lista))
                   .Where(x => x.Value.Identificado != null)
                   .ToDictionary(x => x.Key, x => $"{x.Value.Identificado!.Nombre}, RFC {x.Value.Identificado.Rfc}, {x.Value.Identificado.Facturas} factura(s)"));
    }
}
