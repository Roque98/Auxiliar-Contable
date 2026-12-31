using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.LibrosContables;

[Authorize]
public class LibrosContablesAppService : AuxiliarContableAppService, ILibrosContablesAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;

    public LibrosContablesAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos, AlmacenDeDocumentos almacen,
        IRepository<PerfilFiscal, Guid> perfiles)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _almacen = almacen;
        _perfiles = perfiles;
    }

    public async Task<CatalogoContableDto> GetCatalogoAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var r = new CatalogoContableDto();
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        r.InicioDeOperaciones = perfil?.Dato(CamposDelPerfil.FechaInicioDeOperaciones)?.Valor;

        // El más reciente es el que usa el motor para la contabilidad electrónica (MesaDeTrabajoAppService).
        var doc = (await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.CatalogoDeCuentas))
            .OrderByDescending(d => d.CreationTime).FirstOrDefault();
        if (doc == null)
        {
            r.Avisos.Add("Todavía no hay catálogo propio: las pólizas usan el código agrupador del SAT. Sube el XML del catálogo (Anexo 24) para usar el tuyo.");
            return r;
        }

        r.Archivo = doc.NombreOriginal;
        r.SubidoUtc = doc.CreationTime;
        try
        {
            r.Cuentas = Leer(await _almacen.LeerAsync(doc));
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException)
        {
            r.Avisos.Add("El archivo del catálogo no se pudo leer como XML del Anexo 24. Vuelve a subirlo.");
        }

        return r;
    }

    /// <summary>Las cuentas del XML del catálogo (Anexo 24: nodos «Ctas»), en el orden del archivo.</summary>
    public static List<CuentaDelCatalogoDto> Leer(byte[] xml)
    {
        var ajustes = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var lector = XmlReader.Create(new MemoryStream(xml), ajustes);
        var x = XDocument.Load(lector);
        return x.Descendants().Where(e => e.Name.LocalName == "Ctas").Select(e => new CuentaDelCatalogoDto
        {
            NumCta = (string?)e.Attribute("NumCta") ?? "",
            Descripcion = (string?)e.Attribute("Desc") ?? "",
            CodAgrup = (string?)e.Attribute("CodAgrup") ?? "",
            SubCtaDe = string.IsNullOrWhiteSpace((string?)e.Attribute("SubCtaDe")) ? null : (string?)e.Attribute("SubCtaDe"),
            Nivel = int.TryParse((string?)e.Attribute("Nivel"), out var n) ? n : 1,
            Naturaleza = (string?)e.Attribute("Natur") ?? "",
        }).Where(c => c.NumCta.Length > 0).ToList();
    }
}
