using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Permisos;

/// <summary>
/// Las licencias y permisos del negocio (pedido 3-dic-2026): el giro y municipio que se eligieron y, por cada permiso,
/// folio, fechas, el documento en la bóveda, quién lo capturó y si el despacho lo confirmó. El cliente sube y el despacho
/// confirma (o captura él). Una por cliente; el detalle va en JSON (texto, nunca se consulta por dentro), como las rentas.
/// </summary>
public class ExpedienteDePermisos : AuditedAggregateRoot<Guid>
{
    public const int MaxDatosLength = 40_000;

    public Guid OrganizacionId { get; protected set; }

    public string Datos { get; protected set; } = "{}";

    protected ExpedienteDePermisos()
    {
    }

    public ExpedienteDePermisos(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Cambiar(string datos) => Datos = Check.NotNullOrWhiteSpace(datos, nameof(datos), MaxDatosLength);
}
