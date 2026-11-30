using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// De una entidad con propósitos no lucrativos (NIF B-16): qué cuentas son de patrimonio restringido temporal o
/// permanentemente por disposición de los donantes, y qué gastos son de servicios por programa (lo demás es apoyo). El
/// código agrupador del SAT no las distingue, así que lo dice el despacho. Una por cliente; el detalle va en JSON.
/// </summary>
public class RestriccionesDelPatrimonio : AuditedAggregateRoot<Guid>
{
    public const int MaxDatosLength = 20_000;

    public Guid OrganizacionId { get; protected set; }

    public string Datos { get; protected set; } = "{}";

    protected RestriccionesDelPatrimonio()
    {
    }

    public RestriccionesDelPatrimonio(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Cambiar(string datos) => Datos = Check.NotNullOrWhiteSpace(datos, nameof(datos), MaxDatosLength);
}
