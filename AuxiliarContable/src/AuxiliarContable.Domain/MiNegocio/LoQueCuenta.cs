using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Una cosa que el cliente cuenta de su negocio, por tema: un proveedor frecuente y cómo le compra, un cliente, un
/// inventario, una cuenta de banco (sin números), un local que renta, un acreedor… o un apartado «nuevo» con su título.
/// Pueden ser muchas por cliente. Lo «nuevo» lo revisa la IA de la plataforma (qué es, en qué estado financiero y cuenta
/// del código agrupador va y qué documentos esperar al conciliar) y esa revisión queda en la memoria del negocio, que
/// leen la conciliación y el asistente.
/// ⚠️ Es texto libre de la persona: va al asistente y al revisor como DATO, nunca al motor fiscal.
/// </summary>
public class LoQueCuenta : AuditedAggregateRoot<Guid>
{
    public const int MaxTemaLength = 40;
    public const int MaxTituloLength = 120;
    public const int MaxRfcLength = 13;
    public const int MaxTextoLength = 2000;
    public const int MaxRevisionLength = 1500;
    public const int MaxClasificacionLength = 200;
    public const int MaxCuentaLength = 20;
    public const int MaxErrorLength = 300;
    public const int MaxPorCliente = 500;

    /// <summary>El tema de lo que el cliente inventa (no está en los recomendados): se revisa.</summary>
    public const string TemaNuevo = "nuevo";

    public Guid OrganizacionId { get; protected set; }
    public string Tema { get; protected set; } = "";
    public string Titulo { get; protected set; } = "";
    public string? Rfc { get; protected set; }
    public string Texto { get; protected set; } = "";

    /// <summary>Está en la fila para que la IA lo revise.</summary>
    public bool RevisionPedida { get; protected set; }

    /// <summary>Qué es y cómo se concilia, en palabras de la revisión.</summary>
    public string? Revision { get; protected set; }

    /// <summary>«Estado de situación financiera · Pasivo a corto plazo».</summary>
    public string? Clasificacion { get; protected set; }

    /// <summary>El rubro del código agrupador del SAT (205, 601…).</summary>
    public string? Cuenta { get; protected set; }

    public DateTime? RevisadaUtc { get; protected set; }
    public string? ErrorDeRevision { get; protected set; }
    public int Intentos { get; protected set; }

    protected LoQueCuenta()
    {
    }

    public LoQueCuenta(Guid id, Guid organizacionId, string tema) : base(id)
    {
        OrganizacionId = organizacionId;
        Tema = Check.NotNullOrWhiteSpace(tema, nameof(tema), MaxTemaLength);
    }

    public void Cambiar(string titulo, string? rfc, string texto)
    {
        Titulo = Check.NotNullOrWhiteSpace(titulo, nameof(titulo), MaxTituloLength);
        Rfc = string.IsNullOrWhiteSpace(rfc) ? null : Check.Length(rfc, nameof(rfc), MaxRfcLength);
        Texto = Check.Length(texto ?? "", nameof(texto), MaxTextoLength) ?? "";
        if (Tema == TemaNuevo)
        {
            (RevisionPedida, Revision, Clasificacion, Cuenta, RevisadaUtc, ErrorDeRevision, Intentos) = (true, null, null, null, null, null, 0);
        }
    }

    public void Revisar(string revision, string? clasificacion, string? cuenta, DateTime utc)
    {
        Revision = Recortar(revision, MaxRevisionLength);
        Clasificacion = string.IsNullOrWhiteSpace(clasificacion) ? null : Recortar(clasificacion, MaxClasificacionLength);
        Cuenta = string.IsNullOrWhiteSpace(cuenta) ? null : Recortar(cuenta, MaxCuentaLength);
        RevisadaUtc = utc;
        RevisionPedida = false;
        ErrorDeRevision = null;
    }

    /// <summary>Tres fallas y deja de intentarlo (se reintenta si el cliente lo cambia).</summary>
    public void FalloLaRevision(string error)
    {
        ErrorDeRevision = Recortar(error, MaxErrorLength);
        Intentos++;
        if (Intentos >= 3)
        {
            RevisionPedida = false;
        }
    }

    private static string Recortar(string s, int max) => s.Length > max ? s[..max] : s;
}
