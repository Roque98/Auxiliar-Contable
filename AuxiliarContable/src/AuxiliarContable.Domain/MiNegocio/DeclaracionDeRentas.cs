using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Lo que el propio negocio dice de sus rentas (pedido 29-nov-2026), porque las pólizas no siempre bastan: quién es su
/// arrendador y en qué local o sucursal, si es parte relacionada o familiar, en qué cuenta contable registra la renta, o
/// que no paga renta (local propio, negocio en su casa, local prestado). Una por cliente; el detalle va en JSON (texto,
/// nunca se consulta por dentro). Lo captura el cliente o el despacho, en la pantalla o platicándolo con el asistente.
/// </summary>
public class DeclaracionDeRentas : AuditedAggregateRoot<Guid>
{
    public const int MaxDatosLength = 20_000;

    public Guid OrganizacionId { get; protected set; }

    public string Datos { get; protected set; } = "{}";

    protected DeclaracionDeRentas()
    {
    }

    public DeclaracionDeRentas(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Cambiar(string datos) => Datos = Check.NotNullOrWhiteSpace(datos, nameof(datos), MaxDatosLength);
}
