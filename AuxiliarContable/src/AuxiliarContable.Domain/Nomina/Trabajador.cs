using System;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Nomina;

/// <summary>
/// Un trabajador de un cliente (patrón): lo que hace falta para su nómina, su salario base de cotización y sus
/// retenciones. Pedido 18-nov-2026: apartado de nómina del despacho.
/// </summary>
public class Trabajador : FullAuditedAggregateRoot<Guid>
{
    public const int MaxNombreLength = 200;

    public Guid OrganizacionId { get; protected set; }

    /// <summary>Nombre(s), sin apellidos (el IDSE y el CFDI los piden por separado).</summary>
    public string Nombre { get; protected set; } = "";

    public string? PrimerApellido { get; protected set; }
    public string? SegundoApellido { get; protected set; }

    /// <summary>Código postal de su domicilio fiscal (lo pide el CFDI 4.0).</summary>
    public string? CodigoPostal { get; protected set; }

    /// <summary>Número de empleado: la «clave del trabajador» del IDSE y NumEmpleado del recibo.</summary>
    public string? NumeroEmpleado { get; protected set; }

    /// <summary>Unidad de medicina familiar (3 dígitos), para el alta en el IDSE.</summary>
    public string? Umf { get; protected set; }
    public string? Rfc { get; protected set; }
    public string? Curp { get; protected set; }
    public string? Nss { get; protected set; }
    public DateTime FechaIngreso { get; protected set; }
    public DateTime? FechaBaja { get; protected set; }
    public decimal SalarioDiario { get; protected set; }

    /// <summary>Si se captura, manda sobre el que se calcula con el factor de integración.</summary>
    public decimal? SalarioDiarioIntegrado { get; protected set; }

    public int DiasAguinaldo { get; protected set; } = 15;
    public decimal PrimaVacacionalPct { get; protected set; } = 25;

    /// <summary>porcentaje, cuota_fija o veces (aviso de retención del INFONAVIT); null si no tiene crédito.</summary>
    public string? CreditoInfonavitTipo { get; protected set; }

    public decimal? CreditoInfonavitValor { get; protected set; }

    /// <summary>Número de crédito del INFONAVIT (10 dígitos), para el SUA.</summary>
    public string? CreditoInfonavitNumero { get; protected set; }

    /// <summary>Fecha de inicio del descuento (aviso de retención), para el SUA.</summary>
    public DateTime? CreditoInfonavitInicio { get; protected set; }

    /// <summary>Descuento FONACOT por periodo.</summary>
    public decimal? Fonacot { get; protected set; }

    /// <summary>Puesto (ayudante general, cajera…), para los filtros de Personal en Mi negocio.</summary>
    public string? Puesto { get; protected set; }

    public string? Area { get; protected set; }

    /// <summary>indefinido, prueba, capacitacion_inicial, tiempo_determinado, obra_determinada o temporada (LFT 35, 39-A, 39-B).</summary>
    public string? TipoDeContrato { get; protected set; }

    /// <summary>Cuándo termina la prueba, la capacitación o el contrato por tiempo u obra.</summary>
    public DateTime? FinDelContrato { get; protected set; }

    public string? Domicilio { get; protected set; }

    protected Trabajador()
    {
    }

    public Trabajador(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public string NombreCompleto => string.Join(" ", new[] { Nombre, PrimerApellido, SegundoApellido }.Where(x => !string.IsNullOrWhiteSpace(x)));

    public void Identificar(string? primerApellido, string? segundoApellido, string? codigoPostal, string? numeroEmpleado, string? umf)
    {
        PrimerApellido = Limpio(primerApellido, MaxNombreLength);
        SegundoApellido = Limpio(segundoApellido, MaxNombreLength);
        var cp = codigoPostal?.Trim();
        CodigoPostal = cp is { Length: 5 } && cp.All(char.IsDigit) ? cp : null;
        NumeroEmpleado = Limpio(numeroEmpleado, 10);
        var u = umf?.Trim();
        Umf = u is { Length: > 0 and <= 3 } && u.All(char.IsDigit) ? u : null;
    }

    public void Describir(string nombre, string? rfc, string? curp, string? nss, DateTime fechaIngreso, decimal salarioDiario,
        decimal? sdi, int diasAguinaldo, decimal primaVacacionalPct, string? creditoTipo, decimal? creditoValor, decimal? fonacot)
    {
        Nombre = Check.NotNullOrWhiteSpace(nombre, nameof(nombre), MaxNombreLength).Trim();
        Rfc = Limpio(rfc, 13);
        Curp = Limpio(curp, 18);
        Nss = Limpio(nss, 11);
        FechaIngreso = fechaIngreso.Date;
        if (salarioDiario <= 0 || salarioDiario > 1_000_000)
        {
            throw new UserFriendlyException("El salario diario debe ser mayor que cero.");
        }

        SalarioDiario = salarioDiario;
        SalarioDiarioIntegrado = sdi is > 0 ? sdi : null;
        DiasAguinaldo = Math.Clamp(diasAguinaldo, 15, 365);
        PrimaVacacionalPct = Math.Clamp(primaVacacionalPct, 25, 100);
        CreditoInfonavitTipo = creditoTipo is "porcentaje" or "cuota_fija" or "veces" && creditoValor is > 0 ? creditoTipo : null;
        CreditoInfonavitValor = CreditoInfonavitTipo == null ? null : creditoValor;
        Fonacot = fonacot is > 0 ? fonacot : null;
    }

    /// <summary>Número y fecha de inicio del crédito INFONAVIT; solo si tiene crédito.</summary>
    public void RegistrarCredito(string? numero, DateTime? inicio)
    {
        var n = new string((numero ?? "").Where(char.IsDigit).ToArray());
        CreditoInfonavitNumero = CreditoInfonavitTipo != null && n.Length == 10 ? n : null;
        CreditoInfonavitInicio = CreditoInfonavitTipo != null ? inicio?.Date : null;
    }

    public static readonly string[] TiposDeContrato =
        ["indefinido", "prueba", "capacitacion_inicial", "tiempo_determinado", "obra_determinada", "temporada"];

    /// <summary>Lo que pide Personal en Mi negocio (no cambia la nómina).</summary>
    public void DatosLaborales(string? puesto, string? area, string? tipoDeContrato, DateTime? finDelContrato, string? domicilio)
    {
        Puesto = Texto(puesto, 100);
        Area = Texto(area, 100);
        TipoDeContrato = tipoDeContrato is not null && TiposDeContrato.Contains(tipoDeContrato) ? tipoDeContrato : null;
        FinDelContrato = TipoDeContrato is null or "indefinido" ? null : finDelContrato?.Date;
        Domicilio = Texto(domicilio, 500);
    }

    private static string? Texto(string? t, int max)
    {
        var v = t?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }

    public void DarDeBaja(DateTime fecha) => FechaBaja = fecha.Date;

    public void Reingresar() => FechaBaja = null;

    public bool ActivoEn(DateTime inicio, DateTime fin) => FechaIngreso <= fin.Date && (FechaBaja == null || FechaBaja >= inicio.Date);

    private static string? Limpio(string? t, int max)
    {
        var v = t?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
