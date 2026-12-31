using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Boveda;

[Authorize]
public class ClaseDeControlAppService : AuxiliarContableAppService, IClaseDeControlAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;

    public ClaseDeControlAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos)
    {
        _autorizador = autorizador;
        _documentos = documentos;
    }

    public async Task<ClaseDeControlDto> GetClaseAsync(Guid organizacionId, Guid documentoId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        return Describir(await DocumentoAsync(organizacionId, documentoId));
    }

    public async Task<ClaseDeControlDto> ClasificarAsync(Guid organizacionId, Guid documentoId, string clase)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var d = await DocumentoAsync(organizacionId, documentoId);
        d.Clasificar(clase);
        await _documentos.UpdateAsync(d, autoSave: true);
        return Describir(d);
    }

    private async Task<Documento> DocumentoAsync(Guid organizacionId, Guid documentoId)
    {
        var d = await _documentos.FindAsync(documentoId);
        if (d == null || d.OrganizacionId != organizacionId)
        {
            throw new EntityNotFoundException(typeof(Documento), documentoId);
        }

        if (d.Tipo != TipoDeDocumento.ControlInterno)
        {
            throw new UserFriendlyException("Ese archivo no es de control interno.");
        }

        return d;
    }

    private static ClaseDeControlDto Describir(Documento d)
    {
        AnalisisDeDocumento? a = null;
        try
        {
            a = d.Analisis == null ? null : JsonSerializer.Deserialize<AnalisisDeDocumento>(d.Analisis);
        }
        catch (JsonException)
        {
            // Lo leído viejo o roto no impide clasificar: se adivina por el archivo.
        }

        return new ClaseDeControlDto
        {
            DocumentoId = d.Id,
            Nombre = d.NombreOriginal,
            Clase = d.Clase,
            ClaseDetectada = Detectar(a?.Tipo, d.NombreOriginal, d.TipoMime),
            LoQueLei = string.IsNullOrWhiteSpace(a?.QueEs) ? null : a!.QueEs,
        };
    }

    /// <summary>Lo que leyó Claude manda; si no hay, el nombre y el tipo del archivo (una foto suele ser un ticket).</summary>
    public static string Detectar(string? tipoLeido, string nombre, string mime)
    {
        var t = (tipoLeido ?? "").Trim().ToLowerInvariant();
        if (Documento.ClasesDeControl.Contains(t))
        {
            return t;
        }

        if (t.Contains("voucher") || t.Contains("recibo"))
        {
            return "recibo";
        }

        var n = nombre.ToLowerInvariant();
        if (n.Contains("contrato"))
        {
            return "contrato";
        }

        if (n.Contains("reporte") || n.EndsWith(".xlsx") || n.EndsWith(".xls") || n.EndsWith(".csv"))
        {
            return "reporte";
        }

        if (n.Contains("nota"))
        {
            return "nota_de_venta";
        }

        if (n.Contains("vale"))
        {
            return "vale";
        }

        if (mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return "ticket";
        }

        return n.Contains("ticket") || n.Contains("factura") ? "ticket_digital" : "otro";
    }
}
