using System;
using System.Collections.Generic;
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

namespace AuxiliarContable.Bancos;

[Authorize]
public class RevisionDeBancosAppService : AuxiliarContableAppService, IRevisionDeBancosAppService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TipoDeDocumento[] DeBancos = [TipoDeDocumento.EstadoDeCuenta, TipoDeDocumento.ComprobanteDePago];

    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IRepository<RevisionDeBanco, Guid> _revisiones;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly IMotorFiscal _motor;

    public RevisionDeBancosAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos,
        IRepository<RevisionDeBanco, Guid> revisiones, AlmacenDeDocumentos almacen, IMotorFiscal motor)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _revisiones = revisiones;
        _almacen = almacen;
        _motor = motor;
    }

    public async Task<List<ArchivoDeBancoDto>> GetArchivosAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var consulta = (await _documentos.GetQueryableAsync())
            .Where(d => d.OrganizacionId == organizacionId && DeBancos.Contains(d.Tipo))
            .OrderByDescending(d => d.CreationTime)
            .Take(200);
        var docs = await AsyncExecuter.ToListAsync(consulta);
        var ids = docs.Select(d => d.Id).ToList();
        var revisiones = (await _revisiones.GetListAsync(r => r.OrganizacionId == organizacionId && ids.Contains(r.DocumentoId)))
            .ToDictionary(r => r.DocumentoId);
        return docs.Select(d =>
        {
            revisiones.TryGetValue(d.Id, out var r);
            return new ArchivoDeBancoDto
            {
                DocumentoId = d.Id,
                Nombre = d.NombreOriginal,
                Subido = d.CreationTime,
                Clase = r?.Clase ?? DeteccionDeBanco.Clase(d.Tipo, null),
                Banco = r?.Banco,
                Terminacion = r?.Terminacion,
                Revisado = r != null,
                Confirmada = r?.Confirmada ?? false,
            };
        }).ToList();
    }

    public async Task<RevisionDeBancoDto> GetRevisionAsync(Guid organizacionId, Guid documentoId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var documento = await DocumentoAsync(organizacionId, documentoId);
        var revision = await _revisiones.FirstOrDefaultAsync(r => r.OrganizacionId == organizacionId && r.DocumentoId == documentoId);

        // Lo que leyó el motor: siempre para la clase detectada, y para los movimientos si todavía no se revisan.
        CuentaLeida? cuenta = null;
        var movimientos = new List<MovimientoRevisadoDto>();
        string? aviso = null;
        var necesitaLeer = documento.Tipo == TipoDeDocumento.EstadoDeCuenta && revision?.MovimientosJson == null;
        if (necesitaLeer)
        {
            (cuenta, movimientos, aviso) = await LeerAsync(documento);
        }

        var dto = new RevisionDeBancoDto
        {
            DocumentoId = documento.Id,
            Nombre = documento.NombreOriginal,
            ClaseDetectada = DeteccionDeBanco.Clase(documento.Tipo, cuenta),
            AvisoDeLectura = aviso,
            CuadraConElBanco = cuenta?.Cuadra ?? false,
            PuedeEditar = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
        };

        if (revision == null)
        {
            dto.Clase = dto.ClaseDetectada;
            dto.TipoDeCuenta = DeteccionDeBanco.TipoDeCuenta(cuenta);
            dto.Banco = string.IsNullOrWhiteSpace(cuenta?.Banco) ? null : cuenta!.Banco;
            dto.Terminacion = DeteccionDeBanco.Terminacion(cuenta);
            dto.PeriodoInicial = cuenta?.PeriodoInicial;
            dto.PeriodoFinal = cuenta?.PeriodoFinal;
            dto.SaldoInicial = DeteccionDeBanco.Saldo(cuenta, inicial: true);
            dto.SaldoFinal = DeteccionDeBanco.Saldo(cuenta, inicial: false);
            dto.Movimientos = movimientos;
            return dto;
        }

        Copiar(revision, dto);
        // Lo que dio el asistente guiado manda sobre lo leído; lo que no dio, se completa con lo leído.
        dto.Banco ??= string.IsNullOrWhiteSpace(cuenta?.Banco) ? null : cuenta!.Banco;
        dto.Terminacion ??= DeteccionDeBanco.Terminacion(cuenta);
        dto.TipoDeCuenta ??= DeteccionDeBanco.TipoDeCuenta(cuenta);
        dto.PeriodoInicial ??= cuenta?.PeriodoInicial;
        dto.PeriodoFinal ??= cuenta?.PeriodoFinal;
        dto.SaldoInicial ??= DeteccionDeBanco.Saldo(cuenta, inicial: true);
        dto.SaldoFinal ??= DeteccionDeBanco.Saldo(cuenta, inicial: false);
        dto.Movimientos = revision.MovimientosJson == null ? movimientos : Leer(revision.MovimientosJson);
        return dto;
    }

    public async Task<RevisionDeBancoDto> GuardarAsync(Guid organizacionId, Guid documentoId, GuardarRevisionDeBancoDto input)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var documento = await DocumentoAsync(organizacionId, documentoId);
        var revision = await _revisiones.FirstOrDefaultAsync(r => r.OrganizacionId == organizacionId && r.DocumentoId == documentoId);
        var nueva = revision == null;
        revision ??= new RevisionDeBanco(GuidGenerator.Create(), organizacionId, documentoId);
        revision.Describir(input.Clase, input.TipoDeCuenta, input.Banco, input.Terminacion, input.PeriodoInicial, input.PeriodoFinal,
            input.SaldoInicial, input.SaldoFinal, input.Intereses, input.PagoParaNoGenerarIntereses, input.Signo);
        if (input.Movimientos != null)
        {
            var limpios = Limpiar(input.Movimientos);
            revision.PonerMovimientos(JsonSerializer.Serialize(limpios, Json), limpios.Count(m => m.Editado));
        }

        if (input.Confirmar)
        {
            revision.Confirmar(Clock.Now.ToUniversalTime());
        }
        else
        {
            revision.Reabrir();
        }

        if (nueva)
        {
            await _revisiones.InsertAsync(revision, autoSave: true);
        }
        else
        {
            await _revisiones.UpdateAsync(revision, autoSave: true);
        }

        var dto = new RevisionDeBancoDto
        {
            DocumentoId = documento.Id,
            Nombre = documento.NombreOriginal,
            ClaseDetectada = revision.Clase,
            PuedeEditar = true,
            Movimientos = revision.MovimientosJson == null ? [] : Leer(revision.MovimientosJson),
        };
        Copiar(revision, dto);
        return dto;
    }

    /// <summary>Valida lo que manda el cliente: fecha corta, concepto acotado, abono o cargo, importe positivo.</summary>
    public static List<MovimientoRevisadoDto> Limpiar(List<MovimientoRevisadoDto> movimientos)
    {
        if (movimientos.Count > RevisionDeBanco.MaxMovimientos)
        {
            throw new UserFriendlyException($"Son demasiados movimientos (más de {RevisionDeBanco.MaxMovimientos}).");
        }

        return movimientos.Select((m, i) =>
        {
            var naturaleza = m.Naturaleza?.Trim().ToLowerInvariant();
            if (naturaleza is not ("abono" or "cargo"))
            {
                throw new UserFriendlyException($"El movimiento {i + 1} debe ser entrada (abono) o salida (cargo).");
            }

            if (m.Importe < 0)
            {
                throw new UserFriendlyException($"El importe del movimiento {i + 1} va sin signo: la entrada o salida ya lo dice.");
            }

            return new MovimientoRevisadoDto
            {
                Fecha = Corto(m.Fecha, 10),
                Concepto = Corto(m.Concepto, 300) ?? "",
                Naturaleza = naturaleza,
                Importe = Math.Round(m.Importe, 2),
                Saldo = m.Saldo,
                Editado = m.Editado,
                Antes = m.Editado ? Corto(m.Antes, 400) : null,
            };
        }).ToList();
    }

    private async Task<Documento> DocumentoAsync(Guid organizacionId, Guid documentoId)
    {
        var documento = await _documentos.FindAsync(documentoId);
        if (documento == null || documento.OrganizacionId != organizacionId)
        {
            throw new EntityNotFoundException(typeof(Documento), documentoId);
        }

        if (!DeBancos.Contains(documento.Tipo))
        {
            throw new UserFriendlyException("Ese archivo no es de bancos.");
        }

        return documento;
    }

    private async Task<(CuentaLeida? Cuenta, List<MovimientoRevisadoDto> Movimientos, string? Aviso)> LeerAsync(Documento documento)
    {
        try
        {
            var lectura = await _motor.LeerEstadosDeCuentaAsync([new ArchivoParaElMotor(documento.NombreOriginal, await _almacen.LeerAsync(documento))]);
            var cuenta = lectura.Cuentas.FirstOrDefault();
            var movimientos = lectura.Cuentas.SelectMany(c => c.Movimientos).Select(m => new MovimientoRevisadoDto
            {
                Fecha = m.Fecha,
                Concepto = string.Join(" · ", new[] { m.Concepto, m.Contraparte }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct()),
                Naturaleza = m.Naturaleza == "abono" ? "abono" : "cargo",
                Importe = Math.Abs(m.Importe),
                Saldo = m.Saldo,
            }).ToList();
            var aviso = cuenta == null
                ? "No pude leer movimientos en este archivo. Puedes capturarlos tú o subir una versión más clara."
                : null;
            return (cuenta, movimientos, aviso);
        }
        catch (MotorFiscalNoDisponibleException)
        {
            return (null, [], "El lector de estados de cuenta no está disponible en este momento. Intenta en unos minutos o captura los movimientos.");
        }
    }

    private static void Copiar(RevisionDeBanco r, RevisionDeBancoDto dto)
    {
        dto.Clase = r.Clase;
        dto.TipoDeCuenta = r.TipoDeCuenta;
        dto.Banco = r.Banco;
        dto.Terminacion = r.Terminacion;
        dto.PeriodoInicial = r.PeriodoInicial;
        dto.PeriodoFinal = r.PeriodoFinal;
        dto.SaldoInicial = r.SaldoInicial;
        dto.SaldoFinal = r.SaldoFinal;
        dto.Intereses = r.Intereses;
        dto.PagoParaNoGenerarIntereses = r.PagoParaNoGenerarIntereses;
        dto.Signo = r.Signo;
        dto.Revisado = true;
        dto.Confirmada = r.Confirmada;
        dto.Correcciones = r.Correcciones;
    }

    private static List<MovimientoRevisadoDto> Leer(string json) =>
        JsonSerializer.Deserialize<List<MovimientoRevisadoDto>>(json, Json) ?? [];

    private static string? Corto(string? valor, int max)
    {
        var v = valor?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
