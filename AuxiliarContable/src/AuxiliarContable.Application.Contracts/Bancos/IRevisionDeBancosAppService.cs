using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Bancos;

/// <summary>
/// Bancos en «Mi información» (Excel «Para claudio»): lo que el sistema leyó de cada archivo para que el cliente lo
/// revise, lo corrija y diga «esta información ya está correcta». Ver al cliente para leer; subir para corregir.
/// </summary>
public interface IRevisionDeBancosAppService : IApplicationService
{
    /// <summary>Los archivos de bancos del cliente (estados de cuenta y transferencias) y si ya se revisaron.</summary>
    Task<List<ArchivoDeBancoDto>> GetArchivosAsync(Guid organizacionId);

    /// <summary>La revisión de un archivo: lo guardado o, si no se ha revisado, lo que lee el motor (con qué cree que es).</summary>
    Task<RevisionDeBancoDto> GetRevisionAsync(Guid organizacionId, Guid documentoId);

    /// <summary>Guarda lo que el cliente corrigió (y, si así lo dice, lo da por correcto).</summary>
    Task<RevisionDeBancoDto> GuardarAsync(Guid organizacionId, Guid documentoId, GuardarRevisionDeBancoDto input);
}

public class ArchivoDeBancoDto
{
    public Guid DocumentoId { get; set; }
    public string Nombre { get; set; } = "";
    public DateTime Subido { get; set; }
    public string Clase { get; set; } = "";
    public string? Banco { get; set; }
    public string? Terminacion { get; set; }
    public bool Revisado { get; set; }
    public bool Confirmada { get; set; }
}

public class RevisionDeBancoDto
{
    public Guid DocumentoId { get; set; }
    public string Nombre { get; set; } = "";

    /// <summary>Lo que el sistema cree que es (lo que se le pregunta «¿es correcto?»).</summary>
    public string ClaseDetectada { get; set; } = "";

    public string Clase { get; set; } = "";
    public string? TipoDeCuenta { get; set; }
    public string? Banco { get; set; }
    public string? Terminacion { get; set; }
    public string? PeriodoInicial { get; set; }
    public string? PeriodoFinal { get; set; }
    public decimal? SaldoInicial { get; set; }
    public decimal? SaldoFinal { get; set; }
    public decimal? Intereses { get; set; }
    public decimal? PagoParaNoGenerarIntereses { get; set; }
    public string? Signo { get; set; }
    public List<MovimientoRevisadoDto> Movimientos { get; set; } = [];

    /// <summary>Ya se guardó alguna vez (si no, todo viene del lector).</summary>
    public bool Revisado { get; set; }

    public bool Confirmada { get; set; }
    public int Correcciones { get; set; }

    /// <summary>El lector no pudo con el archivo (no detiene la revisión: se capturan a mano).</summary>
    public string? AvisoDeLectura { get; set; }

    /// <summary>El banco imprimió totales y cuadran con lo leído.</summary>
    public bool CuadraConElBanco { get; set; }

    public bool PuedeEditar { get; set; }
}

public class MovimientoRevisadoDto
{
    public string? Fecha { get; set; }
    public string Concepto { get; set; } = "";

    /// <summary>«abono» (entra) o «cargo» (sale).</summary>
    public string Naturaleza { get; set; } = "";

    public decimal Importe { get; set; }
    public decimal? Saldo { get; set; }

    /// <summary>Lo cambió el cliente (y lo que decía antes, para la bitácora del despacho).</summary>
    public bool Editado { get; set; }

    public string? Antes { get; set; }
}

public class GuardarRevisionDeBancoDto
{
    public string Clase { get; set; } = "";
    public string? TipoDeCuenta { get; set; }
    public string? Banco { get; set; }
    public string? Terminacion { get; set; }
    public string? PeriodoInicial { get; set; }
    public string? PeriodoFinal { get; set; }
    public decimal? SaldoInicial { get; set; }
    public decimal? SaldoFinal { get; set; }
    public decimal? Intereses { get; set; }
    public decimal? PagoParaNoGenerarIntereses { get; set; }
    public string? Signo { get; set; }

    /// <summary>Null = no se tocaron los movimientos (los datos del asistente guiado, antes de leer el archivo).</summary>
    public List<MovimientoRevisadoDto>? Movimientos { get; set; }

    /// <summary>«Esta información ya está correcta».</summary>
    public bool Confirmar { get; set; }
}
