using System;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.MiNegocio;

/// <summary>Ver <see cref="IAcercaDelNegocioAppService"/>.</summary>
[Authorize]
public class AcercaDelNegocioAppService : AuxiliarContableAppService, IAcercaDelNegocioAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<AcercaDelNegocio, Guid> _textos;

    public AcercaDelNegocioAppService(Autorizador autorizador, IRepository<AcercaDelNegocio, Guid> textos)
    {
        _autorizador = autorizador;
        _textos = textos;
    }

    public async Task<AcercaDelNegocioDto> GetAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        return await DescribirAsync(organizacionId, await _textos.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId));
    }

    public async Task<AcercaDelNegocioDto> GuardarAsync(Guid organizacionId, GuardarAcercaDelNegocioDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var texto = (entrada.Texto ?? "").Trim();
        if (texto.Length > AcercaDelNegocio.MaxTextoLength)
        {
            throw new UserFriendlyException($"Es muy largo: máximo {AcercaDelNegocio.MaxTextoLength} caracteres.");
        }

        var existente = await _textos.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId);
        if (texto.Length == 0)
        {
            if (existente is not null)
            {
                await _textos.DeleteAsync(existente, autoSave: true);
            }

            return await DescribirAsync(organizacionId, null);
        }

        if (existente is null)
        {
            existente = new AcercaDelNegocio(GuidGenerator.Create(), organizacionId);
            existente.Cambiar(texto);
            await _textos.InsertAsync(existente, autoSave: true);
        }
        else
        {
            existente.Cambiar(texto);
            await _textos.UpdateAsync(existente, autoSave: true);
        }

        return await DescribirAsync(organizacionId, existente);
    }

    private async Task<AcercaDelNegocioDto> DescribirAsync(Guid organizacionId, AcercaDelNegocio? texto) => new()
    {
        Texto = texto?.Texto ?? "",
        MaxTexto = AcercaDelNegocio.MaxTextoLength,
        PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
        ActualizadoUtc = texto is null ? null : texto.LastModificationTime ?? texto.CreationTime,
    };
}
