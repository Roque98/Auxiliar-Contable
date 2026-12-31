using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Personal;

/// <summary>
/// Posible personal por contratar (Excel «Para claudio», 30-dic-2026: «posible personal para contratar, los que estén en
/// meses de prueba, los de contrato indefinido o definido»). No es trabajador todavía: no entra a la nómina. Cuando se
/// contrata se da de alta en Nómina y este registro se quita.
/// </summary>
public class Candidato : AuditedAggregateRoot<Guid>
{
    public Guid OrganizacionId { get; protected set; }
    public string Nombre { get; protected set; } = "";
    public string? Curp { get; protected set; }
    public string? Rfc { get; protected set; }
    public string? Puesto { get; protected set; }
    public string? Area { get; protected set; }
    public string? Telefono { get; protected set; }
    public string? Domicilio { get; protected set; }
    public string? Notas { get; protected set; }

    protected Candidato()
    {
    }

    public Candidato(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Describir(string nombre, string? curp, string? rfc, string? puesto, string? area, string? telefono, string? domicilio, string? notas)
    {
        Nombre = Check.NotNullOrWhiteSpace(nombre, nameof(nombre), 200).Trim();
        Curp = Texto(curp, 18)?.ToUpperInvariant();
        Rfc = Texto(rfc, 13)?.ToUpperInvariant();
        Puesto = Texto(puesto, 100);
        Area = Texto(area, 100);
        Telefono = Texto(telefono, 20);
        Domicilio = Texto(domicilio, 500);
        Notas = Texto(notas, 1000);
    }

    private static string? Texto(string? t, int max)
    {
        var v = t?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
