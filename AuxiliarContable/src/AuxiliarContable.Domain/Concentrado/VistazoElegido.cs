using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Concentrado;

/// <summary>
/// Un vistazo que el cliente (o el despacho) eligió del catálogo para su «Vistazo rápido»: una cuenta o un tema
/// («Dinero en caja y bancos», «Proveedores por pagar»…). Son del cliente: los ve quien ve al cliente. Solo se puede
/// elegir lo que trae el catálogo; no se inventan.
/// </summary>
public class VistazoElegido : CreationAuditedAggregateRoot<Guid>
{
    public const int MaxClaveLength = 40;
    public const int MaxPorCliente = 40;

    public Guid OrganizacionId { get; protected set; }
    public string Clave { get; protected set; } = "";
    public int Orden { get; protected set; }

    protected VistazoElegido()
    {
    }

    public VistazoElegido(Guid id, Guid organizacionId, string clave, int orden) : base(id)
    {
        OrganizacionId = organizacionId;
        Clave = Check.NotNullOrWhiteSpace(clave, nameof(clave), MaxClaveLength);
        Orden = orden;
    }
}
