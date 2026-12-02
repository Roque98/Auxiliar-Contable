using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.MiNegocio;

/// <summary>Ver <see cref="ILoQueCuentaAppService"/>.</summary>
[Authorize]
public class LoQueCuentaAppService : AuxiliarContableAppService, ILoQueCuentaAppService
{
    private static readonly Regex FormatoDeRfc = new(@"^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$");

    /// <summary>Diez dígitos o más seguidos (con espacios o guiones): una cuenta, una CLABE o una tarjeta. No se guardan.</summary>
    private static readonly Regex NumeroDeCuenta = new(@"\d(?:[ \-]?\d){9,}");

    private readonly Autorizador _autorizador;
    private readonly IRepository<LoQueCuenta, Guid> _cosas;
    private readonly IdentificadorDeTerceros _identificador;

    public LoQueCuentaAppService(Autorizador autorizador, IRepository<LoQueCuenta, Guid> cosas, IdentificadorDeTerceros identificador)
    {
        _autorizador = autorizador;
        _cosas = cosas;
        _identificador = identificador;
    }

    public async Task<LoQueCuentaDto> GetAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var cosas = await _cosas.GetListAsync(c => c.OrganizacionId == organizacionId);
        var identificados = await _identificador.IdentificarAsync(organizacionId, cosas);
        return new LoQueCuentaDto
        {
            Cosas = cosas.OrderBy(c => c.Tema, StringComparer.Ordinal).ThenBy(c => c.Titulo, StringComparer.CurrentCulture)
                .Select(c => Describir(c, identificados.GetValueOrDefault(c.Id))).ToList(),
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
            Maximo = LoQueCuenta.MaxPorCliente,
            MaxTexto = LoQueCuenta.MaxTextoLength,
        };
    }

    public Task<List<GrupoDeTemasDto>> GetTemasAsync() =>
        Task.FromResult(TemasDelNegocio.Recomendados.Concat(TemasDelNegocio.DelCodigoAgrupador())
            .GroupBy(t => (t.Estado, t.Seccion))
            .Select(g => new GrupoDeTemasDto
            {
                Estado = g.Key.Estado, Seccion = g.Key.Seccion,
                Temas = g.Select(t => new TemaDto { Clave = t.Clave, Nombre = t.Nombre, Pregunta = t.Pregunta, Agregar = t.Agregar, ConRfc = t.ConRfc, Cuenta = t.Cuenta }).ToList(),
            })
            .ToList());

    public async Task<CosaQueCuentaDto> GuardarAsync(Guid organizacionId, GuardarCosaQueCuentaDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var titulo = (entrada.Titulo ?? "").Trim();
        var texto = (entrada.Texto ?? "").Trim();
        var rfc = string.IsNullOrWhiteSpace(entrada.Rfc) ? null : entrada.Rfc.Trim().ToUpperInvariant();
        if (titulo.Length == 0)
        {
            throw new UserFriendlyException("Ponle un nombre o un título.");
        }

        if (titulo.Length > LoQueCuenta.MaxTituloLength || texto.Length > LoQueCuenta.MaxTextoLength)
        {
            throw new UserFriendlyException($"Es muy largo: el título hasta {LoQueCuenta.MaxTituloLength} caracteres y el texto hasta {LoQueCuenta.MaxTextoLength}.");
        }

        if (rfc is not null && !FormatoDeRfc.IsMatch(rfc))
        {
            throw new UserFriendlyException($"El RFC «{rfc}» no tiene el formato de un RFC.");
        }

        if (NumeroDeCuenta.IsMatch(titulo) || NumeroDeCuenta.IsMatch(texto))
        {
            throw new UserFriendlyException("No escribas números de cuenta, CLABE ni de tarjeta: aquí no se guardan. Basta con el banco y para qué la usas.");
        }

        LoQueCuenta cosa;
        if (entrada.Id is { } id)
        {
            // Lo de otro cliente es como si no existiera (404)
            cosa = await _cosas.FirstOrDefaultAsync(c => c.Id == id && c.OrganizacionId == organizacionId)
                   ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(LoQueCuenta), id);
            cosa.Cambiar(titulo, rfc, texto);
            await _cosas.UpdateAsync(cosa, autoSave: true);
        }
        else
        {
            var tema = (entrada.Tema ?? "").Trim();
            if (tema != LoQueCuenta.TemaNuevo && TemasDelNegocio.Buscar(tema) is null)
            {
                throw new UserFriendlyException("Ese tema no existe.");
            }

            if (await _cosas.CountAsync(c => c.OrganizacionId == organizacionId) >= LoQueCuenta.MaxPorCliente)
            {
                throw new UserFriendlyException($"Ya hay {LoQueCuenta.MaxPorCliente} cosas: quita las que ya no apliquen antes de agregar más.");
            }

            cosa = new LoQueCuenta(GuidGenerator.Create(), organizacionId, tema);
            cosa.Cambiar(titulo, rfc, texto);
            await _cosas.InsertAsync(cosa, autoSave: true);
        }

        return Describir(cosa, (await _identificador.IdentificarAsync(organizacionId, [cosa])).GetValueOrDefault(cosa.Id));
    }

    public async Task QuitarAsync(Guid organizacionId, Guid id)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var cosa = await _cosas.FirstOrDefaultAsync(c => c.Id == id && c.OrganizacionId == organizacionId)
                   ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(LoQueCuenta), id);
        await _cosas.DeleteAsync(cosa, autoSave: true);
    }

    public async Task<ConstanciaLeidaDto> LeerConstanciaAsync(Guid organizacionId, Volo.Abp.Content.IRemoteStreamContent archivo)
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
        return new ConstanciaLeidaDto { Rfc = datos.Rfc, Nombre = datos.Nombre, Regimen = datos.Regimen, CodigoPostal = datos.CodigoPostal };
    }

    private static TerceroDeLasFacturasDto Tercero(IdentificadorDeTerceros.Tercero t, double parecido) =>
        new() { Rfc = t.Rfc, Nombre = t.Nombre, Parecido = parecido, Facturas = t.Facturas, Total = t.Total };

    private static CosaQueCuentaDto Describir(LoQueCuenta c, IdentificadorDeTerceros.Resultado? id) => new()
    {
        Lado = IdentificadorDeTerceros.LadoDe(c.Tema),
        Identificado = id?.Identificado is { } t ? Tercero(t, id.Parecido) : null,
        Candidatos = id?.Candidatos.Select(x => Tercero(x.Tercero, x.Parecido)).ToList() ?? [],
        Id = c.Id, Tema = c.Tema, NombreDelTema = TemasDelNegocio.NombreDe(c.Tema), Titulo = c.Titulo, Rfc = c.Rfc, Texto = c.Texto,
        EsNueva = c.Tema == LoQueCuenta.TemaNuevo,
        EstadoDeRevision = c.Tema != LoQueCuenta.TemaNuevo ? "no_aplica" : c.RevisionPedida ? "pendiente" : c.RevisadaUtc is null ? "sin_revisar" : "revisada",
        Revision = c.Revision, Clasificacion = c.Clasificacion, Cuenta = c.Cuenta,
        ActualizadoUtc = c.LastModificationTime ?? c.CreationTime,
    };
}
