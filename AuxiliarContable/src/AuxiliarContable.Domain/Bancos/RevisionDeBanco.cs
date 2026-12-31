using System;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Bancos;

/// <summary>
/// Lo que el cliente revisó de un archivo de bancos (Excel «Para claudio», hoja Información, Bancos): qué es (estado de
/// cuenta, reporte, transferencia…), de qué cuenta, los saldos y los movimientos tal como quedaron después de que él
/// corrigió lo que el lector leyó mal. Cuando dice «esta información ya está correcta» queda confirmada: es el estado de
/// cuenta en limpio que se usa para conciliar. Uno por documento.
/// </summary>
public class RevisionDeBanco : AuditedAggregateRoot<Guid>
{
    public static readonly string[] Clases = ["estado_de_cuenta", "reporte_de_movimientos", "transferencia", "reporte_personal", "inversiones", "otro"];
    public static readonly string[] TiposDeCuenta = ["debito", "credito", "sofipo", "inversion", "otro"];

    /// <summary>Cómo marca el banco las entradas y salidas: columnas separadas, abonos con «+» o abonos con «−».</summary>
    public static readonly string[] Signos = ["columnas", "abono_positivo", "abono_negativo"];

    public const int MaxMovimientos = 3000;

    public Guid OrganizacionId { get; protected set; }
    public Guid DocumentoId { get; protected set; }
    public string Clase { get; protected set; } = "estado_de_cuenta";
    public string? TipoDeCuenta { get; protected set; }
    public string? Banco { get; protected set; }
    public string? Terminacion { get; protected set; }
    public string? PeriodoInicial { get; protected set; }
    public string? PeriodoFinal { get; protected set; }
    public decimal? SaldoInicial { get; protected set; }
    public decimal? SaldoFinal { get; protected set; }

    /// <summary>Tarjeta de crédito: intereses cobrados y pago para no generar intereses.</summary>
    public decimal? Intereses { get; protected set; }

    public decimal? PagoParaNoGenerarIntereses { get; protected set; }
    public string? Signo { get; protected set; }

    /// <summary>Los movimientos revisados (JSON). Null = todavía no los revisa: se leen del archivo.</summary>
    public string? MovimientosJson { get; protected set; }

    public int Correcciones { get; protected set; }
    public bool Confirmada { get; protected set; }
    public DateTime? ConfirmadaUtc { get; protected set; }

    protected RevisionDeBanco()
    {
    }

    public RevisionDeBanco(Guid id, Guid organizacionId, Guid documentoId) : base(id)
    {
        OrganizacionId = organizacionId;
        DocumentoId = documentoId;
    }

    public void Describir(string clase, string? tipoDeCuenta, string? banco, string? terminacion, string? periodoInicial,
        string? periodoFinal, decimal? saldoInicial, decimal? saldoFinal, decimal? intereses, decimal? pagoParaNoGenerarIntereses,
        string? signo)
    {
        Clase = Clases.Contains(clase) ? clase : throw new UserFriendlyException("Ese tipo de información de bancos no existe.");
        TipoDeCuenta = string.IsNullOrWhiteSpace(tipoDeCuenta) ? null
            : TiposDeCuenta.Contains(tipoDeCuenta) ? tipoDeCuenta : throw new UserFriendlyException("Ese tipo de cuenta no existe.");
        Signo = string.IsNullOrWhiteSpace(signo) ? null
            : Signos.Contains(signo) ? signo : throw new UserFriendlyException("No reconozco esa forma de marcar entradas y salidas.");
        var t = terminacion?.Trim();
        if (!string.IsNullOrEmpty(t) && (t.Length > 4 || !t.All(char.IsDigit)))
        {
            throw new UserFriendlyException("La terminación de la cuenta son los últimos 4 dígitos.");
        }

        Terminacion = string.IsNullOrEmpty(t) ? null : t;
        Banco = Texto(banco, 80);
        PeriodoInicial = Texto(periodoInicial, 10);
        PeriodoFinal = Texto(periodoFinal, 10);
        SaldoInicial = saldoInicial;
        SaldoFinal = saldoFinal;
        Intereses = intereses;
        PagoParaNoGenerarIntereses = pagoParaNoGenerarIntereses;
    }

    public void PonerMovimientos(string? json, int correcciones)
    {
        MovimientosJson = json;
        Correcciones = Math.Max(0, correcciones);
    }

    public void Confirmar(DateTime utc)
    {
        Confirmada = true;
        ConfirmadaUtc = utc;
    }

    /// <summary>Si la vuelve a cambiar, deja de estar confirmada hasta que diga otra vez que ya está correcta.</summary>
    public void Reabrir()
    {
        Confirmada = false;
        ConfirmadaUtc = null;
    }

    private static string? Texto(string? valor, int max)
    {
        var v = valor?.Trim();
        if (string.IsNullOrEmpty(v))
        {
            return null;
        }

        return v.Length > max ? v[..max] : v;
    }
}
