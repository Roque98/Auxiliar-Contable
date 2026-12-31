using System;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Nomina;

/// <summary>
/// Un documento de nómina asignado a un trabajador (o a «Información en general» si afecta a todos) con su materia
/// (LFT, LISR, IMSS, INFONAVIT, FONACOT, previsión social u otros), qué es, el periodo y el fundamento (Excel «Para
/// claudio», hoja Información, Nómina). Lo propone el sistema y el cliente o el despacho lo corrige.
/// </summary>
public class ClasificacionDeNomina : CreationAuditedAggregateRoot<Guid>
{
    public static readonly string[] Materias = ["lft", "lisr", "imss", "infonavit", "fonacot", "prevision_social", "otros"];

    public Guid OrganizacionId { get; protected set; }
    public Guid DocumentoId { get; protected set; }

    /// <summary>Null = «Información en general»: lo que afecta a todos (lista de raya, SUA del mes…).</summary>
    public Guid? TrabajadorId { get; protected set; }

    public string Materia { get; protected set; } = "otros";
    public string? Detalle { get; protected set; }
    public string? Periodo { get; protected set; }
    public string? Fundamento { get; protected set; }

    /// <summary>sistema o usuario.</summary>
    public string Origen { get; protected set; } = "sistema";

    public string? Nota { get; protected set; }

    protected ClasificacionDeNomina()
    {
    }

    public ClasificacionDeNomina(Guid id, Guid organizacionId, Guid documentoId, Guid? trabajadorId, string materia, string? detalle,
        string? periodo, string? fundamento, string origen, string? nota) : base(id)
    {
        OrganizacionId = organizacionId;
        DocumentoId = documentoId;
        TrabajadorId = trabajadorId;
        Materia = Materias.Contains(materia) ? materia : throw new UserFriendlyException("Esa materia de nómina no existe.");
        Detalle = Corto(detalle, 120);
        Periodo = Corto(periodo, 60);
        Fundamento = Corto(fundamento, 400);
        Origen = origen == "usuario" ? "usuario" : "sistema";
        Nota = Corto(nota, 500);
    }

    private static string? Corto(string? v, int max)
    {
        var t = v?.Trim();
        return string.IsNullOrEmpty(t) ? null : t.Length > max ? t[..max] : t;
    }
}
