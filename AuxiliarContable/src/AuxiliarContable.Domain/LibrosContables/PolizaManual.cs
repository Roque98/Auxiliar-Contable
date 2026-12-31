using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.LibrosContables;

/// <summary>
/// Una póliza capturada a mano por el despacho (ajustes, provisiones, depreciación, reclasificaciones, cierre…), como en
/// un sistema contable. Se suma a las pólizas que genera el motor del mes al armar la balanza y los estados.
/// Los movimientos se guardan como JSON de <c>MovimientoContable</c>.
/// </summary>
public class PolizaManual : FullAuditedAggregateRoot<Guid>
{
    public const int MaxConceptoLength = 500;
    public const int MaxTipoLength = 16;

    public Guid OrganizacionId { get; protected set; }
    public int Anio { get; protected set; }
    public int Mes { get; protected set; }
    /// <summary>Diario, Ingresos o Egresos.</summary>
    public string Tipo { get; protected set; } = "Diario";
    public int Numero { get; protected set; }
    public DateOnly Fecha { get; protected set; }
    public string Concepto { get; protected set; } = "";
    public string Movimientos { get; protected set; } = "[]";

    protected PolizaManual() { }

    public PolizaManual(Guid id, Guid organizacionId, string tipo, int numero, DateOnly fecha, string concepto, string movimientos) : base(id)
    {
        OrganizacionId = organizacionId;
        Cambiar(tipo, numero, fecha, concepto, movimientos);
    }

    public void Cambiar(string tipo, int numero, DateOnly fecha, string concepto, string movimientos)
    {
        Tipo = tipo;
        Numero = numero;
        Fecha = fecha;
        Anio = fecha.Year;
        Mes = fecha.Month;
        Concepto = concepto.Length > MaxConceptoLength ? concepto[..MaxConceptoLength] : concepto;
        Movimientos = movimientos;
    }
}
