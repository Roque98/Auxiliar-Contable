using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Lo que el despacho o el cliente dicen de sus clientes y el sistema no puede saber solo (3-dic-2026): por ahora, cuáles son
/// gobierno y de qué nivel (no hay padrón oficial de RFC de entes públicos). Una por negocio; el detalle va en JSON (texto,
/// nunca se consulta por dentro). Lo que se declara manda sobre lo que adivina el nombre.
/// </summary>
public class ClasificacionDeClientes : AuditedAggregateRoot<Guid>
{
    public const int MaxDatosLength = 20_000;

    public Guid OrganizacionId { get; protected set; }

    public string Datos { get; protected set; } = "{}";

    protected ClasificacionDeClientes()
    {
    }

    public ClasificacionDeClientes(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Cambiar(string datos) => Datos = Check.NotNullOrWhiteSpace(datos, nameof(datos), MaxDatosLength);
}
