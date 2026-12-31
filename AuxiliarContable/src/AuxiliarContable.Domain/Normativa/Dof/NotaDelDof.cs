using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Normativa.Dof;

/// <summary>
/// Una publicación del Diario Oficial de la Federación (API del SIDOF) ya clasificada: qué materia toca, qué leyes de la
/// biblioteca mueve, qué hace (reforma, expide, abroga, reglas, anexo, indicador) y qué tan importante es para el despacho.
/// </summary>
public class NotaDelDof : CreationAuditedAggregateRoot<Guid>
{
    public const int MaxTituloLength = 2000;
    public const int MaxOrganismoLength = 300;
    public const int MaxCortoLength = 40;
    public const int MaxLeyesLength = 400;
    public const int MaxMotivoLength = 500;

    /// <summary>codNota del SIDOF: con él se arma la liga al DOF.</summary>
    public int CodNota { get; protected set; }
    public DateOnly Fecha { get; protected set; }
    /// <summary>Matutina, Vespertina o Extraordinaria.</summary>
    public string Edicion { get; protected set; } = "";
    public string Organismo { get; protected set; } = "";
    public string Titulo { get; protected set; } = "";
    public string Materia { get; protected set; } = "";
    public string Accion { get; protected set; } = "";
    /// <summary>0 nada que ver, 1 de contexto, 2 importante, 3 núcleo fiscal.</summary>
    public int Relevancia { get; protected set; }
    /// <summary>Claves de la biblioteca que toca, separadas por coma (LISR,RMF…).</summary>
    public string Leyes { get; protected set; } = "";
    public string Motivo { get; protected set; } = "";

    protected NotaDelDof()
    {
    }

    public NotaDelDof(Guid id, int codNota, DateOnly fecha, string edicion, string organismo, string titulo, ClasificacionDelDof c)
        : base(id)
    {
        CodNota = codNota;
        Fecha = fecha;
        Edicion = Recortar(edicion, MaxCortoLength);
        Organismo = Recortar(organismo, MaxOrganismoLength);
        Titulo = Recortar(titulo, MaxTituloLength);
        Clasificar(c);
    }

    public void Clasificar(ClasificacionDelDof c)
    {
        Materia = Recortar(c.Materia, MaxCortoLength);
        Accion = Recortar(c.Accion, MaxCortoLength);
        Relevancia = c.Relevancia;
        Leyes = Recortar(string.Join(",", c.Leyes), MaxLeyesLength);
        Motivo = Recortar(c.Motivo, MaxMotivoLength);
    }

    private static string Recortar(string? s, int max) => (s ?? "").Length <= max ? s ?? "" : s![..max];
}
